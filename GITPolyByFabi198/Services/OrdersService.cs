using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace GITPolyByFabi198.Services
{
    public class OrdersService
    {


        private readonly AuthService _authService = AuthService.Instance;
        private readonly LabelService _labelService = new LabelService();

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
                    UrlAjaxCompleta = "https://git.gestionresellers.com.ar" + ajaxNode.GetAttributeValue("href", "");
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

    }
}
