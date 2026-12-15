using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.EnviaServices;
using GITPolyByFabi198.Services.GITServices;
using GITPolyByFabi198.Services.GoogleServices;
using GITPolyByFabi198.Services.LabelServices;
using HtmlAgilityPack;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.OrderServices
{
    public class OrdersService : IOrdersService
    {
        private readonly IAuthService _authService;
        private readonly ILabelService _labelService;
        private readonly IGoogleService _googleService;
        private readonly IEnviaService _enviaService;

        private HashSet<string> _shopifyIdsCorreoCache = null;

        public OrdersService()
            : this(AuthService.Instance, new LabelService(), GoogleService.Instance, new EnviaService())
        {
        }

        public OrdersService(
            IAuthService authService,
            ILabelService labelService,
            IGoogleService googleService,
            IEnviaService enviaService)
        {
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _labelService = labelService ?? throw new ArgumentNullException(nameof(labelService));
            _googleService = googleService ?? throw new ArgumentNullException(nameof(googleService));
            _enviaService = enviaService ?? throw new ArgumentNullException(nameof(enviaService));
        }

        public void LimpiarCacheEnvia()
        {
            _shopifyIdsCorreoCache = null;
        }

        public async Task<bool> SubirDocumentoOrdenAsync(string idOrden, string rutaPdfLocal, string trackingNumber)
        {
            if (string.IsNullOrWhiteSpace(idOrden) || string.IsNullOrWhiteSpace(rutaPdfLocal) || !File.Exists(rutaPdfLocal))
                return false;

            try
            {
                return await GitRetryPolicy.EjecutarConReintentosInfinitosAsync(async () =>
                {
                    var client = _authService.GetHttpClient();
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
                    form.Add(fileContent, "document", $"{descripcion}.pdf");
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

        public async Task<OrdenDetails> ProcesarBusquedaDeOrdenAsync(string idOrden, bool webViewInicializado)
        {
            if (string.IsNullOrEmpty(idOrden) || !webViewInicializado) return null;

            try
            {
                string urlOrden = $"{UrlModel.BuscarOrden}{idOrden}";
                string htmlContent = await GitRetryPolicy.EjecutarConReintentosInfinitosAsync(
                    () => _authService.GetHtmlPageAsync(urlOrden),
                    $"ProcesarBusquedaDeOrden {idOrden}");

                var doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=') or contains(@href, '/checkout/?id=')]");
                string urlCalculada = ajaxNode != null
                    ? UrlModel.BaseUrl + ajaxNode.GetAttributeValue("href", "")
                    : urlOrden;

                string codFabricante = "";
                if (ajaxNode != null)
                {
                    string idListaEmpaque = GitOrderHtmlParser.ExtraerIdListaEmpaque(doc);
                    codFabricante = await ObtenerCodigoFabricanteDesdeFeederAsync(idListaEmpaque, "");
                }

                return new OrdenDetails
                {
                    Id = idOrden,
                    UrlOrden = urlOrden,
                    Titulo = $"Despacho de la Orden de Venta ID {idOrden}",
                    Fecha = "Fecha: " + GitOrderHtmlParser.ExtractTdValue(doc, "Fecha"),
                    Cliente = "Cliente: " + GitOrderHtmlParser.ExtractTdValue(doc, "Cliente"),
                    Transporte = "Transporte: " + GitOrderHtmlParser.ExtractTdValue(doc, "Transporte"),
                    Notas = "Notas: " + GitOrderHtmlParser.ExtractTdValue(doc, "Notas"),
                    NotasInternas = "Notas Internas:\n" + GitOrderHtmlParser.ExtractTdValue(doc, "Notas Internas"),
                    CodigoFabricante = !string.IsNullOrWhiteSpace(codFabricante) ? $"Cód. Fabricante: {codFabricante}" : "",
                    Etiqueta = await _labelService.CargarEtiquetaOrdenAsync(idOrden),
                    UrlAjaxCompleta = urlCalculada
                };
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ERROR SCRAPING ID {idOrden}]: {ex.Message}");
                return null;
            }
        }

        private async Task<string> ObtenerCodigoFabricanteDesdeFeederAsync(string idListaEmpaque, string nombreArticuloObjetivo)
        {
            if (string.IsNullOrWhiteSpace(idListaEmpaque)) return "";

            try
            {
                string baseUrlLimpia = UrlModel.BaseUrl.TrimEnd('/');
                string urlFeeder = $"{baseUrlLimpia}/modulos/sales_orders/checkout/sopl_items_feeder";

                string jsonResponse;
                try
                {
                    jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, new Dictionary<string, string> { { "id", idListaEmpaque } });
                }
                catch
                {
                    jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, new Dictionary<string, string>
                    {
                        { "id", idListaEmpaque },
                        { "tg_paginate_items_no", "1" }
                    });
                }

                if (string.IsNullOrWhiteSpace(jsonResponse)) return "";

                using JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse);
                JsonElement root = jsonDoc.RootElement;
                if (!root.TryGetProperty("items", out JsonElement itemsArray) || itemsArray.ValueKind != JsonValueKind.Array)
                    return "";

                string primerMnfcValido = "";

                foreach (JsonElement item in itemsArray.EnumerateArray())
                {
                    string mnfcRaw = item.TryGetProperty("mnfc", out JsonElement mnfcProp) ? (mnfcProp.GetString() ?? "") : "";
                    string mnfcLimpio = GitOrderHtmlParser.LimpiarHtml(mnfcRaw);

                    if (string.IsNullOrWhiteSpace(mnfcLimpio)) continue;
                    if (string.IsNullOrEmpty(primerMnfcValido)) primerMnfcValido = mnfcLimpio;

                    if (!string.IsNullOrWhiteSpace(nombreArticuloObjetivo) &&
                        item.TryGetProperty("description", out JsonElement descProp))
                    {
                        string descLimpia = GitOrderHtmlParser.LimpiarHtml(descProp.GetString() ?? "");
                        if (descLimpia.IndexOf(nombreArticuloObjetivo, StringComparison.OrdinalIgnoreCase) >= 0 ||
                            nombreArticuloObjetivo.IndexOf(descLimpia, StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            return mnfcLimpio;
                        }
                    }
                }

                return primerMnfcValido;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[SOPL_ITEMS_FEEDER ERROR] {ex.Message}");
                return "";
            }
        }

        public Task<List<OrderFlex>> ObtenerOrdenesFlexAbiertasAsync(string idTienda)
            => _googleService.ObtenerOrdenesAbiertas(idTienda);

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
                _shopifyIdsCorreoCache = await GitRetryPolicy.EjecutarConReintentosInfinitosAsync(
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

            string jsonResponse = await GitRetryPolicy.EjecutarConReintentosInfinitosAsync(async () =>
            {
                string resp = await _authService.PostJsonFeederAsync(urlFeeder, formData, cancellationToken);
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
                JsonElement ordersArray = doc.RootElement.GetProperty("orders");
                int cantidadDeOrdenes = ordersArray.GetArrayLength();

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
                    if (orden.TryGetProperty("__row_attributes", out JsonElement rowAttrs) &&
                        rowAttrs.TryGetProperty("class", out JsonElement classProp))
                    {
                        claseCss = classProp.GetString() ?? "";
                    }

                    string actionsHtml = orden.GetProperty("actions").GetString() ?? "";
                    string idOrden = GitOrderHtmlParser.ExtraerIdDeActions(actionsHtml);

                    if (esShopify)
                    {
                        if (!string.Equals(claseCss, "no_serials", StringComparison.OrdinalIgnoreCase))
                            continue;

                        string shopifyId = EnviaService.ExtraerShopifyId(orden.GetRawText());
                        if (string.IsNullOrWhiteSpace(shopifyId))
                        {
                            string htmlOrden = await GitRetryPolicy.EjecutarConReintentosInfinitosAsync(async () =>
                            {
                                string html = await _authService.GetHtmlPageAsync($"{UrlModel.BuscarOrden}{idOrden}", cancellationToken);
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

        public async Task<(string descripcion, string etiqueta)> EnriquecerOrden(
    string id,
    CancellationToken cancellationToken = default)
        {
            var idsLimpios = (id ?? "")
                .Split(new[] { ' ', ',', '/', '-' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(x => x.All(char.IsDigit))
                .ToList();

            if (idsLimpios.Count == 0)
                return ($"ID inválido ({id})", "Sin Etiqueta");

            string idConsultar = idsLimpios[0];
            string sufijoMultiOrden = idsLimpios.Count > 1
                ? $" [+{idsLimpios.Count - 1}: {string.Join(", ", idsLimpios.Skip(1))}]"
                : "";

            try
            {
                string urlOrden = $"{UrlModel.BuscarOrden}{idConsultar}";
                string htmlContent = await GitRetryPolicy.EjecutarConReintentosLimitadosAsync(async () =>
                {
                    string html = await _authService.GetHtmlPageAsync(urlOrden, cancellationToken);
                    if (string.IsNullOrWhiteSpace(html) || !html.Contains("<html", StringComparison.OrdinalIgnoreCase))
                        throw new Exception("HTML vacío o incompleto al enriquecer orden.");
                    return html;
                }, $"EnriquecerOrden HTML {idConsultar}", maxReintentos: 3, cancellationToken: cancellationToken);

                var doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                var (esPcOCombo, tipoDetectado, idArticulo, nombrePrimerArticulo, cantidadLimpia) =
                    GitOrderHtmlParser.ParsearArticulosOrden(doc);

                string articuloScrapeado;
                if (esPcOCombo)
                {
                    articuloScrapeado = tipoDetectado;
                }
                else
                {
                    string idListaEmpaque = GitOrderHtmlParser.ExtraerIdListaEmpaque(doc);
                    string codigoFabricante = await ObtenerCodigoFabricanteDesdeFeederAsync(idListaEmpaque, nombrePrimerArticulo);

                    string sufijoCodFab = !string.IsNullOrWhiteSpace(codigoFabricante) ? $" [{codigoFabricante}]" : "";
                    string sufijoId = !string.IsNullOrEmpty(idArticulo) ? $" ({idArticulo})" : "";
                    string sufijoCantidad = !string.IsNullOrEmpty(cantidadLimpia) ? $" (x{cantidadLimpia})" : "";

                    articuloScrapeado = $"{nombrePrimerArticulo}{sufijoCodFab}{sufijoId}{sufijoCantidad}";
                }

                string etiquetaScrapeada = "Sin Etiqueta";
                string fechaEtiqueta = "";
                string urlFeeder = $"{UrlModel.EtiquetaOrden}{idConsultar}";
                var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                string jsonResponse = await GitRetryPolicy.EjecutarConReintentosLimitadosAsync(async () =>
                {
                    string resp = await _authService.PostJsonFeederAsync(urlFeeder, formData, cancellationToken);
                    if (string.IsNullOrWhiteSpace(resp) || resp.TrimStart().StartsWith("<"))
                        throw new Exception("GIT devolvió respuesta vacía o HTML en feeder_documents.");
                    return resp;
                }, $"EnriquecerOrden Docs {idConsultar}", maxReintentos: 3, cancellationToken: cancellationToken);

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
                            var linkDoc = new HtmlDocument();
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

                return ($"{articuloScrapeado}{sufijoMultiOrden}", etiquetaScrapeada);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return ($"No se pudo consultar orden #{idConsultar} en GIT{sufijoMultiOrden}", "Error GIT");
            }
        }
    }

    public class OrdersPerPageResult
    {
        public List<OrdenModel> Ordenes { get; set; }
        public bool HayMasPaginas { get; set; }
    }
}