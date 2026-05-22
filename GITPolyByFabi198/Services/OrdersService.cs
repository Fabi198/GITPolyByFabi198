using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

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

                //_idOrdenMain = idOrden;


                string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=')]");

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
                    UrlAjaxCompleta = "https://git.gestionresellers.com.ar" + ajaxNode.GetAttributeValue("href", "")


                };

                /*
                if (ajaxNode != null)
                {
                    string urlAjaxCompleta = 
                    _urlOrdenOriginal = urlAjaxCompleta;
                    WebPreview.CoreWebView2.Navigate(urlAjaxCompleta);
                }
                else
                {

                    WebPreview.CoreWebView2.Navigate(urlOrden);
                }
                */

                return detalles;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar la orden {idOrden}: {ex.Message}");
            }

            return new OrdenDetails();
        }

        private string ExtractTdValue(HtmlDocument doc, string headerText)
        {
            var node = doc.DocumentNode.SelectSingleNode($"//th[text()='{headerText}']/following-sibling::td");
            return node != null ? node.InnerText.Trim() : "";
        }

        public async Task<List<string>> ObtenerOrdenesFlexAbiertasAsync(string idTienda)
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


                        if (cantidadDeOrdenes == 0)
                        {
                            result.HayMasPaginas = false;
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

                            // Seteamos el ID en la cola para que la Tarea 2 empiece a morderlo
                            colaIdsCompartida.Enqueue(idOrden);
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
    }


    public class OrdersPerPageResult
    {
        public List<OrdenModel> Ordenes { get; set; }
        public bool HayMasPaginas { get; set; }
    }
}
