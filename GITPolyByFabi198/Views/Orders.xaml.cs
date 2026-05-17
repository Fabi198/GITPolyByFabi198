using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.IO;
using System.Collections.Concurrent;

namespace GITPolyByFabi198.Views
{
    /// <summary>
    /// Lógica de interacción para Orders.xaml
    /// </summary>
    public partial class Orders : Window
    {

        private readonly AuthService _authService;
        private string _urlDescargaEtiqueta = string.Empty;
        private bool _webViewInicializado = false;
        private string _idOrdenMain = "";
        private bool _descargadorCorriendo = false;
        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();
        private ConcurrentQueue<string> _colaIdsParaEnriquecer = new ConcurrentQueue<string>();


        public Orders(AuthService authService)
        {
            InitializeComponent();

            _authService = authService;

            this.Loaded += Orders_Loaded;

            LstAbiertas.ItemsSource = OrdenesAbiertas;
            LstCerradas.ItemsSource = OrdenesCerradas;
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                
                await WebPreview.EnsureCoreWebView2Async(null);

                
                var cookies = _authService.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
                string sessionIdValue = "";
                foreach (Cookie c in cookies)
                {
                    if (c.Name == "session_id") { sessionIdValue = c.Value; break; }
                }

                if (!string.IsNullOrEmpty(sessionIdValue))
                {
                    
                    var cookieManager = WebPreview.CoreWebView2.CookieManager;
                    var chromiumCookie = cookieManager.CreateCookie("session_id", sessionIdValue, "git.gestionresellers.com.ar", "/");
                    cookieManager.AddOrUpdateCookie(chromiumCookie);
                }

                _webViewInicializado = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al inicializar el entorno de navegación: {ex.Message}");
            }

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {

                if (!args.IsSuccess) return;

                await Task.Delay(300);

                WebPreview.Focus();
                if (WebPreview.CoreWebView2 != null)
                {
                    // CoreWebView2.MoveFocus no está disponible en todas las versiones del SDK.
                    // En su lugar solicitamos que el documento tome el foco vía script.
                    try
                    {
                        await WebPreview.CoreWebView2.ExecuteScriptAsync("if(document && document.body) document.body.focus();");
                    }
                    catch (Exception) { /* No crítico si falla */ }
                }

                //string scriptPorId = "document.getElementById('auto_select').checked = true;";
                /*
                string scriptAutoSelect = @"
                    var cb = document.getElementById('auto_select');
                        if (cb) {
                            // 1. Lo tildamos si no está tildado ya
                            cb.checked = true;

                            // 2. Intentamos disparar el evento 'change' emulando el comportamiento nativo
                            var event = new Event('change', { bubbles: true });
                            cb.dispatchEvent(event);

                    // 3. ESTRATEGIA DEFINITIVA: Llamamos directamente a la función que vimos en la consola.
                    // Si el listener está registrado de forma global en el entorno, esto lo ejecuta de una.
                        if (typeof auto_select === 'function') {
                            auto_select();
                        } else if (typeof cb.auto_select === 'function') {
                            cb.auto_select();
                        }
                    }
                 ";
                */
                string scriptSimple = @"
    var cb = document.getElementById('auto_select');
    if (cb) {
        cb.checked = true; // Pasamos el IF de la función
        auto_select();      // Disparamos el motor nativo del laburo
    }
";

                try
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(scriptSimple);

                }
                catch (Exception jsEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Error al inyectar JS en el WebView2: {jsEx.Message}");
                }

            };
        }




        private async Task ProcesarBusquedaDeOrdenAsync(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            this.Cursor = Cursors.Wait;

            try
            {
                
                _idOrdenMain = idOrden;

                
                string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                
                TxtTituloOrden.Text = $"Despacho de la Orden de Venta ID {idOrden}";
                TxtFechaOrden.Text = "Fecha: " + ExtractTdValue(doc, "Fecha");
                TxtClienteOrden.Text = "Cliente: " + ExtractTdValue(doc, "Cliente");
                TxtTransporteOrden.Text = "Transporte: " + ExtractTdValue(doc, "Transporte");
                TxtNotasOrden.Text = "Notas: " + ExtractTdValue(doc, "Notas");
                TxtNotasInternasOrden.Text = "Notas Internas:\n" + ExtractTdValue(doc, "Notas Internas");

                await CargarEtiquetaOrdenAsync(idOrden);

                
                OrderDetails.Visibility = Visibility.Visible;

                
                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=')]");
                if (ajaxNode != null)
                {
                    string urlAjaxCompleta = "https://git.gestionresellers.com.ar" + ajaxNode.GetAttributeValue("href", "");
                    WebPreview.CoreWebView2.Navigate(urlAjaxCompleta);
                }
                else
                {
                    
                    WebPreview.CoreWebView2.Navigate(urlOrden);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar la orden {idOrden}: {ex.Message}");
            }
            finally
            {
                this.Cursor = Cursors.Arrow;
            }
        }

        private async void LstAbiertas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            
            if (LstAbiertas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                
                await ProcesarBusquedaDeOrdenAsync(ordenSeleccionada.Id);
            }
        }

        private async void SearchOrderButton_Click(object sender, RoutedEventArgs e)
        {
            string idOrden = OrderIdTextBox.Text.Trim();
            await ProcesarBusquedaDeOrdenAsync(idOrden);

        }

        private string ExtractTdValue(HtmlDocument doc, string headerText)
        {
            var node = doc.DocumentNode.SelectSingleNode($"//th[text()='{headerText}']/following-sibling::td");
            return node != null ? node.InnerText.Trim() : "";
        }

        private async Task CargarEtiquetaOrdenAsync(string idOrden)
        {
            string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={idOrden}";


            var formData = new Dictionary<string, string>
            {
                { "tg_paginate_documents_no", "1" },
                { "_", "" }
            };

            try
            {

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);


                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (root.TryGetProperty("documents", out JsonElement documents) && documents.GetArrayLength() > 0)
                    {
                        JsonElement primerDoc = documents[0];
                        string nombrePdf = primerDoc.GetProperty("name").GetString();
                        string downloadHtml = primerDoc.GetProperty("download").GetString();


                        HtmlDocument linkDoc = new HtmlDocument();
                        linkDoc.LoadHtml(downloadHtml);
                        var aTag = linkDoc.DocumentNode.SelectSingleNode("//a");

                        if (aTag != null)
                        {
                            _urlDescargaEtiqueta = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/" + aTag.GetAttributeValue("href", "");


                            BtnEtiqueta.Content = nombrePdf;
                            BtnEtiqueta.Visibility = Visibility.Visible;
                        }
                    }
                    else
                    {
                        BtnEtiqueta.Visibility = Visibility.Collapsed;
                    }
                }
            }
            catch
            {
                BtnEtiqueta.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_urlDescargaEtiqueta))
            {

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = _urlDescargaEtiqueta,
                    UseShellExecute = true
                });
            }
        }

        private async void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            string idTienda = ObtenerIdTiendaSeleccionada();
            if (string.IsNullOrEmpty(idTienda)) return;

            // Bloqueo rápido de interfaz solo para la primera consulta masiva
            this.Cursor = Cursors.Wait;
            OrdenesAbiertas.Clear();
            OrdenesCerradas.Clear();
            _colaIdsParaEnriquecer = new ConcurrentQueue<string>();

            _ = Tarea1_DescargarYAgregarPaginasAsync(idTienda);
            _ = Tarea2_EnriquecerDatosEnFlujoAsync();

        }

        private async Task Tarea1_DescargarYAgregarPaginasAsync(string tiendaId)
        {
            _descargadorCorriendo = true;
            string urlFeeder = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_feeder";
            int paginaActual = 1;
            bool hayMasPaginas = true;

            while (hayMasPaginas)
            {
                var formData = new Dictionary<string, string>
                {
                    { "search_by", "search" }, { "customer", "" }, { "courier", "" },
                    { "branch_office", "" }, { "shipment_method", "" },
                    { "employee_id", tiendaId }, { "warehouse_id", "" },
                    { "tg_paginate_orders_no", paginaActual.ToString() }, { "_", "" }
                };

                try
                {
                    // Descargamos UNA sola página
                    string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);

                    using (JsonDocument doc = JsonDocument.Parse(jsonResponse))
                    {
                        JsonElement root = doc.RootElement;

                        if (root.TryGetProperty("orders", out JsonElement ordersArray) && ordersArray.ValueKind == JsonValueKind.Array)
                        {
                            int cantidadDeOrdenes = ordersArray.GetArrayLength();

                            // Condición de corte: página vacía
                            if (cantidadDeOrdenes == 0)
                            {
                                hayMasPaginas = false;
                                break;
                            }

                            // Procesamos los 10 resultados de ESTA página
                            foreach (JsonElement orden in ordersArray.EnumerateArray())
                            {
                                // Filtro 1: Mercado Envíos
                                string mlCarrier = orden.GetProperty("ml_carrier").GetString() ?? "";
                                if (!mlCarrier.Contains("MERCADO ENVÍOS")) continue;

                                // Filtro 2: Descartar cerradas viejas
                                string claseCss = "";
                                if (orden.TryGetProperty("__row_attributes", out JsonElement rowAttrs) && rowAttrs.TryGetProperty("class", out JsonElement classProp))
                                {
                                    claseCss = classProp.GetString() ?? "";
                                }
                                if (claseCss == "all_pls_closed") continue;

                                string actionsHtml = orden.GetProperty("actions").GetString() ?? "";
                                string idOrden = ExtraerIdDeActions(actionsHtml);

                                // ¡Mágia de la opción 2!: Agregamos al ListBox de inmediato.
                                // El usuario ya lo ve en pantalla a los pocos segundos de iniciar.
                                App.Current.Dispatcher.Invoke(() => {
                                    OrdenesAbiertas.Add(new OrdenModel { Id = idOrden });
                                });

                                // Seteamos el ID en la cola para que la Tarea 2 empiece a morderlo
                                _colaIdsParaEnriquecer.Enqueue(idOrden);
                            }

                            paginaActual++; // Avanzamos a la siguiente página web
                        }
                        else
                        {
                            hayMasPaginas = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error en Tarea 1 (Pág {paginaActual}): {ex.Message}");
                    hayMasPaginas = false;
                }

                
                await Task.Delay(50);
            }

            _descargadorCorriendo = false;
        }

        private async Task Tarea2_EnriquecerDatosEnFlujoAsync()
        {
            
            while (_descargadorCorriendo || !_colaIdsParaEnriquecer.IsEmpty)
            {
                
                if (_colaIdsParaEnriquecer.TryDequeue(out string id))
                {
                    try
                    {
                        
                        string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={id}";
                        string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                        HtmlDocument doc = new HtmlDocument();
                        doc.LoadHtml(htmlContent);

                        var nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tbody//tr[contains(@class,'even') or contains(@class,'odd')][1]/td[2]") ??
                                              doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tr[1]/td[2]");
                        string articuloScrapeado = nodoDescripcion != null ? System.Net.WebUtility.HtmlDecode(nodoDescripcion.InnerText.Trim()) : "Sin descripción";

                        
                        string etiquetaScrapeada = "Sin Etiqueta";
                        string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={id}";
                        var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                        string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                        using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                        {
                            JsonElement root = jsonDoc.RootElement;
                            if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                            {
                                string namePdf = docs[0].GetProperty("name").GetString() ?? "";
                                etiquetaScrapeada = FormatearNombreEtiqueta(namePdf);
                            }
                        }

                        
                        var ordenAModificar = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                        if (ordenAModificar != null)
                        {
                            ordenAModificar.Descripcion = articuloScrapeado;
                            ordenAModificar.Etiqueta = etiquetaScrapeada;
                        }
                    }
                    catch
                    {
                        var ordenFallida = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                        if (ordenFallida != null)
                        {
                            ordenFallida.Etiqueta = "Error";
                            ordenFallida.Descripcion = "Detalle no disponible";
                        }
                    }

                    
                    await Task.Delay(150);
                }
                else
                {
                    
                    await Task.Delay(200);
                }
            }
        }

        private async Task<bool> VerificarSiOrdenSigueAbiertaAsync(string idOrden)
        {
            
            string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";

            try
            {
                
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                
                if (string.IsNullOrEmpty(htmlContent) ||
                    htmlContent.Contains("Bienvenidos a GIT") ||
                    htmlContent.Contains("Lista de Ordenes de Venta"))
                {
                    
                    return false;
                }

                
                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                
                var nodoCerrado = doc.DocumentNode.SelectSingleNode("//td[contains(text(), 'Cerrado')]") ??
                                  doc.DocumentNode.SelectSingleNode("//span[contains(text(), 'Cerrada')]");

                if (nodoCerrado != null)
                {
                    return false;
                }

                
                var nodoProgreso = doc.DocumentNode.SelectSingleNode("//p[contains(text(), '0 lista(s) de empaque en progreso')]");
                if (nodoProgreso != null)
                {
                    return false;
                }

                
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al verificar estado de orden {idOrden}: {ex.Message}");

                
                return false;
            }
        }

        private async Task VerificarYActualizarListasLuegoDeAccion(string idOrdenProcesada)
        {
            bool sigueAbierta = await VerificarSiOrdenSigueAbiertaAsync(idOrdenProcesada);

            if (!sigueAbierta)
            {
                
                var ordenCompleta = OrdenesAbiertas.FirstOrDefault(o => o.Id == idOrdenProcesada);

                if (ordenCompleta != null)
                {
                    OrdenesAbiertas.Remove(ordenCompleta);
                    OrdenesCerradas.Add(ordenCompleta);
                }
            }
        }

        private async Task<string> GenerarStringDeOrdenAsync(string idOrden)
        {
            try
            {
                // A) Traemos el HTML individual para sacar el artículo
                string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                // Selector XPath para buscar el primer tr de la tabla "widget" (la de artículos)
                // Tomamos la columna 1 que es la "Descripcion"
                var nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']/tbody/tr[1]/td[@class='col_1' or @lang='NO_LOCALE'][2]");

                // Si el XPath directo falla por estructura, buscamos el primer td hermano del Articulo ID
                if (nodoDescripcion == null)
                {
                    nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]/td[2]");
                }

                string descripcionArticulo = nodoDescripcion != null ? nodoDescripcion.InnerText.Trim() : "Sin descripción de artículo";

                // B) Consultamos el feeder_documents para masticar el nombre de la etiqueta
                string etiquetaFormateada = "Sin Etiqueta";
                string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={idOrden}";
                var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                    {
                        string namePdf = docs[0].GetProperty("name").GetString() ?? ""; // Ejemplo: "mercadoenvio_47085152576.pdf"
                        etiquetaFormateada = FormatearNombreEtiqueta(namePdf);
                    }
                }

                // C) Retornamos el hermoso String consolidado que querías
                // Resultado: "1589334 - 2576 - Mouse Logitech Mx Master 3S..."
                return $"{idOrden} - {etiquetaFormateada} - {descripcionArticulo}";
            }
            catch
            {
                // Si una orden individual falla (ej. se entregó justo en ese segundo), devolvemos un genérico
                return $"{idOrden} - Error al raspar datos - Detalle no disponible";
            }
        }

        
        private string FormatearNombreEtiqueta(string namePdf)
        {
            if (string.IsNullOrEmpty(namePdf)) return "Sin Etiqueta";

            string nombreSinExt = System.IO.Path.GetFileNameWithoutExtension(namePdf).ToLower(); // "mercadoenvio_47085152576"

            // Regla 1: Si empieza con "mercadoenvios" o "mercadoenvio"
            if (nombreSinExt.StartsWith("mercadoenvio"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    return nombreSinExt.Substring(nombreSinExt.Length - 4); // Últimos 4 dígitos
                }
            }
            // Regla 2: Si empieza con E o I
            else if (nombreSinExt.StartsWith("e") || nombreSinExt.StartsWith("i"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    // "E" + los últimos 4 dígitos
                    return "E" + nombreSinExt.Substring(nombreSinExt.Length - 4);
                }
            }

            return namePdf; // Contingencia: si no cumple ninguna regla, deja el nombre original
        }

        private string ExtraerIdDeActions(string actionsHtml)
        {
            // Extrae el ID usando AgilityPack rápido del href
            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(actionsHtml);
            var aTag = doc.DocumentNode.SelectSingleNode("//a");
            if (aTag != null)
            {
                string href = aTag.GetAttributeValue("href", ""); // "/modulos/sales_orders/edit?id=1517141"
                int index = href.IndexOf("id=");
                if (index != -1) return href.Substring(index + 3);
            }
            return "000000";
        }

        private string ObtenerIdTiendaSeleccionada()
        {
            
            if (ComboTiendas.SelectedItem is ComboBoxItem selectedItem)
            {
                return selectedItem.Tag.ToString();
            }

            return "";
        }
    }
}
