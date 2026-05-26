using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using System.Collections.Concurrent;
using System.Text.Json;

namespace GITPolyByFabi198.Services
{
    public class OrdersService
    {


        private readonly AuthService _authService = AuthService.Instance;
        private readonly LabelService _labelService = new LabelService();
        private readonly GoogleService _googleService = GoogleService.Instance;

        public OrdersService() { }


        public async Task<OrdenDetails> ProcesarBusquedaDeOrdenAsync(string idOrden, bool _webViewInicializado)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return null;

            try
            {
                string urlOrden = $"{UrlModel.BuscarOrden}{idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=')]");

                string urlCalculada = ajaxNode != null
                    ? UrlModel.BaseUrl + ajaxNode.GetAttributeValue("href", "")
                    : urlOrden;

                System.Diagnostics.Debug.WriteLine($"[SCRAPE AJAX] ¿Nodo encontrado?: {ajaxNode != null} | URL: {urlCalculada}");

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

        public async Task<List<OrderFlex>> ObtenerOrdenesFlexAbiertasAsync(string idTienda)
        {
            return await _googleService.ObtenerOrdenesAbiertas(idTienda);
        }

        public async Task<OrdersPerPageResult> ObtenerOrdenesOCASA(string idTienda, int paginaActual, string urlFeeder, ConcurrentQueue<string> colaIdsCompartida)
        {
            var result = new OrdersPerPageResult();
            var tempOrdenes = new List<OrdenModel>();


            var formData = new Dictionary<string, string>
                {
                    { "search_by", "search" }, { "customer", "" }, { "courier", "" },
                    { "branch_office", "" }, { "shipment_method", "" },
                    { "employee_id", idTienda }, { "warehouse_id", "" },
                    { "tg_paginate_orders_no", paginaActual.ToString() }, { "_", "" }
                };

            try
            {

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);

                using (JsonDocument doc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = doc.RootElement;

                    if (root.TryGetProperty("orders", out JsonElement ordersArray) && ordersArray.ValueKind == JsonValueKind.Array)
                    {
                        int cantidadDeOrdenes = ordersArray.GetArrayLength();
                        System.Diagnostics.Debug.WriteLine($"Cantidad de ordenes: {cantidadDeOrdenes}");

                        if (cantidadDeOrdenes == 0)
                        {
                            result.HayMasPaginas = false;
                            result.Ordenes = tempOrdenes;

                            return result;
                        }


                        foreach (JsonElement orden in ordersArray.EnumerateArray())
                        {

                            string mlCarrier = orden.GetProperty("ml_carrier").GetString() ?? "";
                            if (!mlCarrier.Contains("MERCADO ENVÍOS")) continue;


                            string claseCss = "";
                            if (orden.TryGetProperty("__row_attributes", out JsonElement rowAttrs) && rowAttrs.TryGetProperty("class", out JsonElement classProp))
                            {
                                claseCss = classProp.GetString() ?? "";
                            }
                            if (claseCss == "all_pls_closed") continue;

                            string actionsHtml = orden.GetProperty("actions").GetString() ?? "";
                            string idOrden = ExtraerIdDeActions(actionsHtml);

                            tempOrdenes.Add(new OrdenModel { Id = idOrden });
                        }

                        result.Ordenes = tempOrdenes;
                        result.HayMasPaginas = true;

                    }
                    else
                    {
                        result.HayMasPaginas = false;
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error en Tarea 1 (Pág {paginaActual}): {ex.Message}");
                result.HayMasPaginas = false;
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

        public async Task<(string descripcion, string etiqueta)> EnriquecerOrden(string id)
        {
            try
            {
                string urlOrden = $"{UrlModel.BuscarOrden}{id}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                var nodosArticulos = doc.DocumentNode.SelectNodes("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]/td[2]");

                string articuloScrapeado = "Sin descripción";

                if (nodosArticulos != null && nodosArticulos.Count > 0)
                {

                    articuloScrapeado = System.Net.WebUtility.HtmlDecode(nodosArticulos[0].InnerText.Trim());


                    bool tieneMother = false;
                    bool tieneGabinete = false;
                    bool tieneRam = false;
                    bool tieneSolido = false;
                    bool tieneMicro = false;


                    if (nodosArticulos.Count >= 5)
                    {
                        foreach (var nodo in nodosArticulos)
                        {
                            string nombreArticulo = System.Net.WebUtility.HtmlDecode(nodo.InnerText.Trim()).ToLower();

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
                }


                string etiquetaScrapeada = "Sin Etiqueta";
                string urlFeeder = $"{UrlModel.EtiquetaOrden}{id}";
                var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                    {
                        string namePdf = docs[0].GetProperty("name").GetString() ?? "";
                        etiquetaScrapeada = _labelService.FormatearNombreEtiqueta(namePdf);
                    }
                }


                return (articuloScrapeado, etiquetaScrapeada);

            } catch
            {
                return ("Detalle no disponible", "Error");
            }
        }
    }


    public class OrdersPerPageResult
    {
        public List<OrdenModel> Ordenes { get; set; }
        public bool HayMasPaginas { get; set; }
    }
}
