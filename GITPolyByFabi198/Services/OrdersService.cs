using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class OrdersService
    {
        private readonly AuthService _authService = AuthService.Instance;
        private readonly LabelService _labelService = new LabelService();
        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly EnviaService _enviaService = new EnviaService();

        private HashSet<string> _shopifyIdsCorreoCache = null;

        public OrdersService() { }

        public void LimpiarCacheEnvia()
        {
            _shopifyIdsCorreoCache = null;
        }

        /// <summary>
        /// Reintenta indefinidamente hasta que GIT devuelva una respuesta válida (o se cancele el token).
        /// La espera crece progresivamente hasta un tope de 5 segundos por intento.
        /// </summary>
        private async Task<T> EjecutarConReintentosInfinitosAsync<T>(
            Func<Task<T>> operacion,
            string contexto,
            Action<string> onReintento = null,
            CancellationToken cancellationToken = default)
        {
            int intento = 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                intento++;

                try
                {
                    return await operacion();
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    int esperaMs = Math.Min(1500 * intento, 5000);
                    System.Diagnostics.Debug.WriteLine($"[GIT REINTENTO #{intento}] {contexto}: {ex.Message} (esperando {esperaMs}ms)");
                    onReintento?.Invoke($"GIT sin respuesta ({contexto}) - Reintento #{intento}...");
                    await Task.Delay(esperaMs, cancellationToken);
                }
            }
        }

        public async Task<bool> SubirDocumentoOrdenAsync(string idOrden, string rutaPdfLocal, string trackingNumber)
        {
            if (string.IsNullOrWhiteSpace(idOrden) || string.IsNullOrWhiteSpace(rutaPdfLocal) || !File.Exists(rutaPdfLocal))
                return false;

            try
            {
                return await EjecutarConReintentosInfinitosAsync(async () =>
                {
                    var handler = new HttpClientHandler
                    {
                        CookieContainer = _authService.GetCookieContainer(),
                        UseCookies = true
                    };

                    using var client = new HttpClient(handler);
                    string baseUrlLimpia = UrlModel.BaseUrl.TrimEnd('/');
                    string idLimpio = idOrden.Trim();
                    string url = $"{baseUrlLimpia}/modulos/sales_orders/so_check_out/add_document/?so={Uri.EscapeDataString(idLimpio)}";

                    using var form = new MultipartFormDataContent();
                    string descripcion = !string.IsNullOrWhiteSpace(trackingNumber)
                        ? trackingNumber.Trim()
                        : Path.GetFileNameWithoutExtension(rutaPdfLocal);

                    form.Add(new StringContent(descripcion), "description");
                    form.Add(new StringContent(""), "notes");
                    form.Add(new StringContent("27"), "type"); // 27 = Etiqueta de Despacho

                    byte[] pdfBytes = await File.ReadAllBytesAsync(rutaPdfLocal);
                    var fileContent = new ByteArrayContent(pdfBytes);
                    fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
                    string nombreArchivo = $"{descripcion}.pdf";
                    form.Add(fileContent, "document", nombreArchivo);

                    form.Add(new StringContent("form_documents"), "_ajax_form_parent_id");

                    using var request = new HttpRequestMessage(HttpMethod.Post, url);
                    request.Headers.Referrer = new Uri($"{baseUrlLimpia}/modulos/sales_orders/so_check_out/so_check_out?sales_order={idLimpio}");
                    request.Content = form;

                    using var response = await client.SendAsync(request);
                    response.EnsureSuccessStatusCode();

                    string htmlRespuesta = await response.Content.ReadAsStringAsync();
                    return htmlRespuesta.Contains("\"status\": \"OK\"") || htmlRespuesta.Contains("Cambios guardados exitosamente");
                }, $"SubirDocumentoOrden {idOrden}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SUBIR DOC GIT ERROR] Orden {idOrden}: {ex.Message}");
                return false;
            }
        }

        public async Task<OrdenDetails> ProcesarBusquedaDeOrdenAsync(string idOrden, bool _webViewInicializado)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return null;

            try
            {
                string urlOrden = $"{UrlModel.BuscarOrden}{idOrden}";
                string htmlContent = await EjecutarConReintentosInfinitosAsync(
                    () => _authService.GetHtmlPageAsync(urlOrden),
                    $"ProcesarBusquedaDeOrden {idOrden}");

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=') or contains(@href, '/checkout/?id=')]");

                string urlCalculada = ajaxNode != null
                    ? UrlModel.BaseUrl + ajaxNode.GetAttributeValue("href", "")
                    : urlOrden;

                System.Diagnostics.Debug.WriteLine($"[SCRAPE AJAX] ¿Nodo encontrado?: {ajaxNode != null} | URL: {urlCalculada}");

                string codFabricante = "";
                if (ajaxNode != null)
                {
                    string idListaEmpaque = ExtraerIdListaEmpaque(doc);
                    codFabricante = await ObtenerCodigoFabricanteDesdeFeederAsync(idListaEmpaque, "");
                }

                OrdenDetails detalles = new OrdenDetails
                {
                    Id = idOrden,
                    UrlOrden = urlOrden,
                    Titulo = $"Despacho de la Orden de Venta ID {idOrden}",
                    Fecha = "Fecha: " + ExtractTdValue(doc, "Fecha"),
                    Cliente = "Cliente: " + ExtractTdValue(doc, "Cliente"),
                    Transporte = "Transporte: " + ExtractTdValue(doc, "Transporte"),
                    Notas = "Notas: " + ExtractTdValue(doc, "Notas"),
                    NotasInternas = "Notas Internas:\n" + ExtractTdValue(doc, "Notas Internas"),
                    CodigoFabricante = !string.IsNullOrWhiteSpace(codFabricante) ? $"Cód. Fabricante: {codFabricante}" : "",
                    Etiqueta = await _labelService.CargarEtiquetaOrdenAsync(idOrden),
                    UrlAjaxCompleta = urlCalculada
                };

                return detalles;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ERROR SCRAPING ID {idOrden}]: {ex.Message}");
            }

            return null;
        }

        private string ExtractTdValue(HtmlDocument doc, string headerText)
        {
            var node = doc.DocumentNode.SelectSingleNode($"//th[text()='{headerText}']/following-sibling::td");
            return node != null ? node.InnerText.Trim() : "";
        }

        private string ExtraerIdListaEmpaque(HtmlDocument doc)
        {
            var nodos = doc.DocumentNode.SelectNodes("//a[contains(@href, 'checkout')]");
            if (nodos != null)
            {
                foreach (var n in nodos)
                {
                    string href = n.GetAttributeValue("href", "");
                    var match = Regex.Match(href, @"[?&]id=(\d+)");
                    if (match.Success)
                    {
                        System.Diagnostics.Debug.WriteLine($"[PACKING ID] Encontrado en href '{href}' -> ID: {match.Groups[1].Value}");
                        return match.Groups[1].Value;
                    }
                }
            }

            var matchHtml = Regex.Match(doc.DocumentNode.OuterHtml, @"checkout/?\?id=(\d+)");
            if (matchHtml.Success)
            {
                System.Diagnostics.Debug.WriteLine($"[PACKING ID] Encontrado en HTML -> ID: {matchHtml.Groups[1].Value}");
                return matchHtml.Groups[1].Value;
            }

            System.Diagnostics.Debug.WriteLine("[PACKING ID] NO encontrado en el HTML de la orden.");
            return "";
        }

        private string LimpiarHtml(string textoHtml)
        {
            if (string.IsNullOrWhiteSpace(textoHtml)) return "";
            var doc = new HtmlDocument();
            doc.LoadHtml(textoHtml);
            return WebUtility.HtmlDecode(doc.DocumentNode.InnerText).Trim();
        }

        private async Task<string> ObtenerCodigoFabricanteDesdeFeederAsync(string idListaEmpaque, string nombreArticuloObjetivo)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(idListaEmpaque)) return "";

                string baseUrlLimpia = UrlModel.BaseUrl.TrimEnd('/');
                string urlFeeder = $"{baseUrlLimpia}/modulos/sales_orders/checkout/sopl_items_feeder";

                var formData = new Dictionary<string, string>
                {
                    { "id", idListaEmpaque }
                };

                string jsonResponse = "";
                try
                {
                    jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                }
                catch
                {
                    var formDataPaginado = new Dictionary<string, string>
                    {
                        { "id", idListaEmpaque },
                        { "tg_paginate_items_no", "1" }
                    };
                    jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formDataPaginado);
                }

                if (string.IsNullOrWhiteSpace(jsonResponse)) return "";

                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (!root.TryGetProperty("items", out JsonElement itemsArray) || itemsArray.ValueKind != JsonValueKind.Array)
                        return "";

                    string primerMnfcValido = "";

                    foreach (JsonElement item in itemsArray.EnumerateArray())
                    {
                        string mnfcRaw = item.TryGetProperty("mnfc", out JsonElement mnfcProp) ? (mnfcProp.GetString() ?? "") : "";
                        string mnfcLimpio = LimpiarHtml(mnfcRaw);

                        if (string.IsNullOrWhiteSpace(mnfcLimpio)) continue;

                        if (string.IsNullOrEmpty(primerMnfcValido))
                            primerMnfcValido = mnfcLimpio;

                        if (!string.IsNullOrWhiteSpace(nombreArticuloObjetivo) &&
                            item.TryGetProperty("description", out JsonElement descProp))
                        {
                            string descLimpia = LimpiarHtml(descProp.GetString() ?? "");
                            if (descLimpia.IndexOf(nombreArticuloObjetivo, StringComparison.OrdinalIgnoreCase) >= 0 ||
                                nombreArticuloObjetivo.IndexOf(descLimpia, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                return mnfcLimpio;
                            }
                        }
                    }

                    return primerMnfcValido;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SOPL_ITEMS_FEEDER ERROR] {ex.Message}");
            }

            return "";
        }

        public async Task<List<OrderFlex>> ObtenerOrdenesFlexAbiertasAsync(string idTienda)
        {
            return await _googleService.ObtenerOrdenesAbiertas(idTienda);
        }

        public async Task<OrdersPerPageResult> ObtenerOrdenesOCASA(
            string idTienda,
            int paginaActual,
            string urlFeeder,
            ConcurrentQueue<string> colaIdsCompartida,
            Action<string> onEstado = null,
            CancellationToken cancellationToken = default)
        {
            var result = new OrdersPerPageResult();
            var tempOrdenes = new List<OrdenModel>();
            bool esShopify = string.Equals(idTienda, "279", StringComparison.OrdinalIgnoreCase);

            if (esShopify && (paginaActual == 1 || _shopifyIdsCorreoCache == null))
            {
                _shopifyIdsCorreoCache = await EjecutarConReintentosInfinitosAsync(
                    () => _enviaService.ObtenerShopifyIdsCorreoArgentinoAsync(),
                    "ObtenerShopifyIdsCorreoArgentino",
                    onEstado,
                    cancellationToken);
            }

            var formData = new Dictionary<string, string>
            {
                { "search_by", "search" }, { "customer", "" }, { "courier", "" },
                { "branch_office", "" }, { "shipment_method", "" },
                { "employee_id", idTienda }, { "warehouse_id", "" },
                { "tg_paginate_orders_no", paginaActual.ToString() }, { "_", "" }
            };

            // Reintentamos esta misma página hasta que GIT devuelva un JSON válido con el nodo "orders"
            string jsonResponse = await EjecutarConReintentosInfinitosAsync(async () =>
            {
                string resp = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                if (string.IsNullOrWhiteSpace(resp) || resp.TrimStart().StartsWith("<"))
                    throw new Exception("GIT devolvió respuesta vacía o HTML en lugar de JSON.");

                using var testDoc = JsonDocument.Parse(resp);
                if (!testDoc.RootElement.TryGetProperty("orders", out var ordersCheck) ||
                    ordersCheck.ValueKind != JsonValueKind.Array)
                {
                    throw new Exception("JSON de GIT sin array 'orders'.");
                }

                return resp;
            }, $"Pág {paginaActual}", onEstado, cancellationToken);

            using (JsonDocument doc = JsonDocument.Parse(jsonResponse))
            {
                JsonElement root = doc.RootElement;
                JsonElement ordersArray = root.GetProperty("orders");

                int cantidadDeOrdenes = ordersArray.GetArrayLength();
                System.Diagnostics.Debug.WriteLine($"Cantidad de ordenes (Pág {paginaActual}): {cantidadDeOrdenes}");

                // Única condición de corte: el servidor respondió bien y la página ya no tiene órdenes
                if (cantidadDeOrdenes == 0)
                {
                    result.HayMasPaginas = false;
                    result.Ordenes = tempOrdenes;
                    return result;
                }

                foreach (JsonElement orden in ordersArray.EnumerateArray())
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    string claseCss = "";
                    if (orden.TryGetProperty("__row_attributes", out JsonElement rowAttrs) && rowAttrs.TryGetProperty("class", out JsonElement classProp))
                    {
                        claseCss = classProp.GetString() ?? "";
                    }

                    string actionsHtml = orden.GetProperty("actions").GetString() ?? "";
                    string idOrden = ExtraerIdDeActions(actionsHtml);

                    if (esShopify)
                    {
                        // 1. En Shopify (279): traemos solo las órdenes en amarillo (sin preparar)
                        if (!string.Equals(claseCss, "no_serials", StringComparison.OrdinalIgnoreCase))
                            continue;

                        // 2. Verificamos que el método de envío en Envia.com sea Correo Argentino (domicilio o sucursal)
                        string rawFila = orden.GetRawText();
                        string shopifyId = EnviaService.ExtraerShopifyId(rawFila);

                        if (string.IsNullOrWhiteSpace(shopifyId))
                        {
                            string htmlOrden = await EjecutarConReintentosInfinitosAsync(async () =>
                            {
                                string html = await _authService.GetHtmlPageAsync($"{UrlModel.BuscarOrden}{idOrden}");
                                if (string.IsNullOrWhiteSpace(html) || !html.Contains("<html", StringComparison.OrdinalIgnoreCase))
                                    throw new Exception("HTML incompleto de orden en GIT.");
                                return html;
                            }, $"ShopifyId Orden {idOrden}", onEstado, cancellationToken);

                            shopifyId = EnviaService.ExtraerShopifyId(htmlOrden);
                        }

                        if (string.IsNullOrWhiteSpace(shopifyId) || _shopifyIdsCorreoCache == null || !_shopifyIdsCorreoCache.Contains(shopifyId))
                            continue;
                    }
                    else
                    {
                        // En Mallweb / Surfweb: filtramos por MERCADO ENVÍOS y descartamos las cerradas
                        string mlCarrier = orden.TryGetProperty("ml_carrier", out JsonElement mlProp)
                            ? (mlProp.GetString() ?? "")
                            : "";

                        if (!mlCarrier.Contains("MERCADO ENVÍOS")) continue;
                        if (claseCss == "all_pls_closed") continue;
                    }

                    tempOrdenes.Add(new OrdenModel { Id = idOrden });
                }

                result.Ordenes = tempOrdenes;
                result.HayMasPaginas = true;
            }

            return result;
        }

        private string ExtraerIdDeActions(string actionsHtml)
        {
            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(actionsHtml);
            var aTag = doc.DocumentNode.SelectSingleNode("//a");
            if (aTag != null)
            {
                string href = aTag.GetAttributeValue("href", "");
                int index = href.IndexOf("id=");
                if (index != -1) return href.Substring(index + 3);
            }
            return "000000";
        }

        public async Task<(string descripcion, string etiqueta)> EnriquecerOrden(
            string id,
            CancellationToken cancellationToken = default)
        {
            string urlOrden = $"{UrlModel.BuscarOrden}{id}";
            string htmlContent = await EjecutarConReintentosInfinitosAsync(async () =>
            {
                string html = await _authService.GetHtmlPageAsync(urlOrden);
                if (string.IsNullOrWhiteSpace(html) || !html.Contains("<html", StringComparison.OrdinalIgnoreCase))
                    throw new Exception("HTML vacío o incompleto al enriquecer orden.");
                return html;
            }, $"EnriquecerOrden HTML {id}", null, cancellationToken);

            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(htmlContent);

            var filasArticulos = doc.DocumentNode.SelectNodes("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]");

            string articuloScrapeado = "Sin descripción";

            if (filasArticulos != null && filasArticulos.Count > 0)
            {
                var primeraFila = filasArticulos[0];
                var celdaId = primeraFila.SelectSingleNode("./td[1]");
                var celdaNombre = primeraFila.SelectSingleNode("./td[2]");
                var inputCantidad = primeraFila.SelectSingleNode("./td[3]//input")
                                    ?? primeraFila.SelectSingleNode(".//input[contains(@name, 'quantity')]");

                string idArticulo = celdaId != null ? WebUtility.HtmlDecode(celdaId.InnerText.Trim()) : "";
                string nombrePrimerArticulo = celdaNombre != null ? WebUtility.HtmlDecode(celdaNombre.InnerText.Trim()) : "Sin descripción";
                string cantidadRaw = inputCantidad != null ? inputCantidad.GetAttributeValue("value", "").Trim() : "";

                string cantidadLimpia = cantidadRaw;
                if (decimal.TryParse(cantidadRaw.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal cantNum))
                {
                    cantidadLimpia = ((int)cantNum).ToString();
                }

                bool tieneMother = false;
                bool tieneGabinete = false;
                bool tieneRam = false;
                bool tieneSolido = false;
                bool tieneMicro = false;

                if (filasArticulos.Count >= 3)
                {
                    foreach (var fila in filasArticulos)
                    {
                        var nodoNombre = fila.SelectSingleNode("./td[2]");
                        if (nodoNombre == null) continue;

                        string nombreArticulo = WebUtility.HtmlDecode(nodoNombre.InnerText.Trim()).ToLower();

                        if (nombreArticulo.Contains("mother") || nombreArticulo.Contains("placa madre")) tieneMother = true;
                        else if (nombreArticulo.Contains("gabinete") || nombreArticulo.Contains("kit gabinete")) tieneGabinete = true;
                        else if (nombreArticulo.Contains("memoria") || nombreArticulo.Contains("ram")) tieneRam = true;
                        else if (nombreArticulo.Contains("ssd") || nombreArticulo.Contains("solido") || nombreArticulo.Contains("sólido")) tieneSolido = true;
                        else if (nombreArticulo.Contains("intel") || nombreArticulo.Contains("amd") || nombreArticulo.Contains("microprocesador") || nombreArticulo.Contains("procesador")) tieneMicro = true;
                    }
                }

                if (tieneMother && tieneGabinete && tieneRam && tieneSolido && tieneMicro)
                {
                    articuloScrapeado = "PC";
                }
                else if (tieneMicro && tieneRam && tieneMother)
                {
                    articuloScrapeado = "Combo";
                }
                else
                {
                    string idListaEmpaque = ExtraerIdListaEmpaque(doc);
                    string codigoFabricante = await ObtenerCodigoFabricanteDesdeFeederAsync(idListaEmpaque, nombrePrimerArticulo);

                    string sufijoCodFab = !string.IsNullOrWhiteSpace(codigoFabricante) ? $" [{codigoFabricante}]" : "";
                    string sufijoId = !string.IsNullOrEmpty(idArticulo) ? $" ({idArticulo})" : "";
                    string sufijoCantidad = !string.IsNullOrEmpty(cantidadLimpia) ? $" (x{cantidadLimpia})" : "";

                    articuloScrapeado = $"{nombrePrimerArticulo}{sufijoCodFab}{sufijoId}{sufijoCantidad}";
                }
            }

            string etiquetaScrapeada = "Sin Etiqueta";
            string fechaEtiqueta = "";
            string urlFeeder = $"{UrlModel.EtiquetaOrden}{id}";
            var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

            string jsonResponse = await EjecutarConReintentosInfinitosAsync(async () =>
            {
                string resp = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                if (string.IsNullOrWhiteSpace(resp) || resp.TrimStart().StartsWith("<"))
                    throw new Exception("GIT devolvió respuesta vacía o HTML en feeder_documents.");
                return resp;
            }, $"EnriquecerOrden Docs {id}", null, cancellationToken);

            using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
            {
                JsonElement root = jsonDoc.RootElement;
                if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                {
                    JsonElement primerDoc = docs[0];
                    string namePdf = primerDoc.GetProperty("name").GetString() ?? "";
                    etiquetaScrapeada = _labelService.FormatearNombreEtiqueta(namePdf);

                    if (primerDoc.TryGetProperty("download", out JsonElement downloadProp))
                    {
                        string downloadHtml = downloadProp.GetString() ?? "";
                        HtmlDocument linkDoc = new HtmlDocument();
                        linkDoc.LoadHtml(downloadHtml);
                        var aTag = linkDoc.DocumentNode.SelectSingleNode("//a");
                        if (aTag != null)
                        {
                            string urlPdf = UrlModel.DescargarEtiqueta + aTag.GetAttributeValue("href", "");
                            fechaEtiqueta = await _labelService.ObtenerFechaDesdeUrlPdfAsync(urlPdf);
                        }
                    }
                }
            }

            if (!string.IsNullOrEmpty(fechaEtiqueta))
            {
                articuloScrapeado = $"{articuloScrapeado} [{fechaEtiqueta}]";
            }

            return (articuloScrapeado, etiquetaScrapeada);
        }
    }

    public class OrdersPerPageResult
    {
        public List<OrdenModel> Ordenes { get; set; }
        public bool HayMasPaginas { get; set; }
    }
}