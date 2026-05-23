using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace GITPolyByFabi198.Views
{
   
    public partial class Orders : Window
    {
        private OrdersViewModel _viewModel => (OrdersViewModel)this.DataContext;
        private readonly WebViewService _webViewService = WebViewService.Instance;
        private readonly LabelService _labelService = new LabelService();
        private string _urlDescargaEtiqueta = string.Empty;
        private string _urlOrdenOriginal = "";
        private bool _webViewInicializado = false;
        private string _idOrdenMain = "";
        private string _nombreEtiMain = "";
        private string _nombrePestanaFlex = "";
        



        public Orders()
        {
            InitializeComponent();

            this.DataContext = new OrdersViewModel();

            this.Loaded += Orders_Loaded;
            this.Closing += Window_Closing;
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _viewModel.DetenerMonitoreoFlex();
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {

            _viewModel.IniciarMonitoreoFlex();

            try
            {

                await WebPreview.EnsureCoreWebView2Async(null);

                var cookiesGIT = AuthService.Instance.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
                string sessionIdValue = cookiesGIT["session_id"]?.Value;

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

            WebPreview.SourceChanged += async (s, args) =>
            {
                await Task.Delay(200);
                string urlActual = WebPreview.Source?.ToString() ?? "";
                string urlOriginalAJAX = _viewModel.DetallesActuales.UrlAjaxCompleta;
                string urlFichaBase = _viewModel.DetallesActuales.UrlOrden;

                if (urlActual.Contains("/modulos/sales_orders/so_check_out/so_check_out") && !string.IsNullOrEmpty(urlOriginalAJAX))
                {
                    System.Diagnostics.Debug.WriteLine("[WEBVIEW ESCUDO] Redirección de GIT capturada. Nos quedamos acá, orden procesada.");
                    return;
                }

                await Task.Delay(200);

                if (_webViewService.OnSourceChanged(WebPreview.Source.ToString(), urlOriginalAJAX))
                {
                    System.Diagnostics.Debug.WriteLine("[WEBVIEW] Inyectando credenciales por radar activo...");
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.scriptInyeccionCompleta(App.PerfilActivo.Username, App.PerfilActivo.Password));
                
                } else
                {

                    if (string.IsNullOrWhiteSpace(urlFichaBase)) return;
                    if (!Uri.IsWellFormedUriString(urlFichaBase, UriKind.Absolute)) return;
                    if (urlActual.Equals(urlFichaBase, StringComparison.OrdinalIgnoreCase)) return;

                    System.Diagnostics.Debug.WriteLine($"[WEBVIEW] Redirección de contingencia manual a ficha base: {urlFichaBase}");
                    WebPreview.CoreWebView2.Navigate(urlFichaBase);
                }
            };

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {

                if (!args.IsSuccess) return;

                await Task.Delay(300);

                string urlActual = WebPreview.Source.ToString();
                string idOrdenActual = _viewModel.DetallesActuales?.Id ?? "";
                string urlOriginalAJAX = _viewModel.DetallesActuales?.UrlAjaxCompleta ?? "";
                System.Diagnostics.Debug.WriteLine($"[RADAR LOGIN JS] Resultado de urlActual: {urlActual}");
                System.Diagnostics.Debug.WriteLine($"[RADAR LOGIN JS] Resultado de urlOriginalAJAX: {urlOriginalAJAX}");

                if (urlActual.Contains("/sales_orders/so_check_out/so_check_out") && !string.IsNullOrEmpty(urlOriginalAJAX))
                {
                    System.Diagnostics.Debug.WriteLine("[RADAR ESCUDO] 🛡️ Se evitó el cierre automático post-AJAX. Limpiando rastro.");

                    _viewModel.DetallesActuales.UrlAjaxCompleta = null;

                    WebPreview.Focus();
                    return;
                }

                var resultado = WebViewService.Instance.OnNavigationCompleted(urlActual, idOrdenActual);


                if (resultado.EsCheckOut)
                {
                    System.Diagnostics.Debug.WriteLine($"[RADAR] Cerrando orden de forma legítima: {resultado.IdOrdenAIdCerrar}");
                    _viewModel.CerrarOrdenLocal(resultado.IdOrdenAIdCerrar);
                    return;
                }

                WebPreview.Focus();
                try
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync("if(document && document.body) document.body.focus();");
                    if (!string.IsNullOrEmpty(resultado.ScriptParaInyectar))
                    {
                        await WebPreview.CoreWebView2.ExecuteScriptAsync(resultado.ScriptParaInyectar);
                    }
                }
                catch (Exception jsEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Error de inyección: {jsEx.Message}");
                }

            };
        }


        // EVENTOS DE DOBLE CLICK
        private async void LstCerradas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {

            if (LstCerradas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                this.Cursor = Cursors.Wait;
                await Task.Delay(1000);
                this.Cursor = Cursors.Arrow;

                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);

            }
        }

        private async void LstAbiertas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {

            if (LstAbiertas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                this.Cursor = Cursors.Wait;
                await Task.Delay(1000);
                this.Cursor = Cursors.Arrow;

                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
            }
        }

        private async void LstCategorias_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is ListBox listBoxActivo && listBoxActivo.SelectedItem is OrdenModel ordenSeleccionada)
            {
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
            }
        }

        // EVENTOS DE CLICK
        private async void SearchOrderButton_Click(object sender, RoutedEventArgs e)
        {
            this.Cursor = Cursors.Wait;
            await Task.Delay(1000);
            this.Cursor = Cursors.Arrow;

            string idOrden = OrderIdTextBox.Text.Trim();
            _viewModel.IdTiendaSeleccionada = ObtenerIdTiendaSeleccionada();
            SearchForOrderFromDifferentAccess(idOrden);

        }

        private async void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {

            var etiqueta = _viewModel.DetallesActuales.Etiqueta;

            if (etiqueta != null && etiqueta.TieneEtiqueta)
            {
                this.Cursor = Cursors.Wait;
                try
                {
                    
                    await _labelService.DescargarEtiqueta(
                        etiqueta.UrlDescarga,
                        etiqueta.NumeroEtiqueta,
                        _viewModel.IdTiendaSeleccionada,
                        _nombrePestanaFlex,
                        _viewModel.DetallesActuales.Id
                    );
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ocurrió un error al procesar la etiqueta: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    this.Cursor = Cursors.Arrow;
                }
            }
        }



        // DE ACA PARA ARRIBA ESTA LIMPIO

        private async void SearchForOrderFromDifferentAccess(string idOrden)
        {

            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            OrdenDetails resultado = await _viewModel.BuscarOrden(idOrden, _webViewInicializado);

            if (resultado != null)
            {
                _idOrdenMain = resultado.Id;
                _urlOrdenOriginal = resultado.UrlAjaxCompleta;
                _viewModel.DetallesActuales = resultado;
                _viewModel.MostrarDetalles = true;


                if (WebPreview.CoreWebView2 != null && !string.IsNullOrEmpty(resultado.UrlAjaxCompleta))
                {
                    _viewModel.ProcesandoBusquedaExterna = true;
                    WebPreview.CoreWebView2.Navigate(resultado.UrlAjaxCompleta);
                }
            }
            else
            {
                MessageBox.Show("No se pudo procesar la orden o los servicios no están listos.");
            }
        }

        private async void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            this.Cursor = Cursors.Wait;
            await Task.Delay(2000);
            this.Cursor = Cursors.Arrow;
            _viewModel.IdTiendaSeleccionada = ObtenerIdTiendaSeleccionada();
            _viewModel.BuscarOrdenesPorTienda();
        }

        private void ConfirmSearchButton_Click(object sender, RoutedEventArgs e)
        {
            BuscarOrdenEnListaResult result = _viewModel.BuscarOrdenEnListas();

            if (result.OrdenEncontrada.Id != "")
            {
                ListBox listaActiva = result.EsAbierta ? LstAbiertas : LstCerradas;
                listaActiva.UpdateLayout();
                listaActiva.ScrollIntoView(result.OrdenEncontrada);
                var listBoxItem = (ListBoxItem)listaActiva.ItemContainerGenerator.ContainerFromItem(result.OrdenEncontrada);
                listBoxItem?.Focus();
            }
        }

        private void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            OrdenModel ordenProcesada = _viewModel.RemoverOrdenDeTodasLasCategorias(_idOrdenMain);

            _viewModel.OrdenesAbiertas.Remove(ordenProcesada);
            _viewModel.OrdenesCerradas.Add(ordenProcesada);


            _idOrdenMain = null;
        }


        

        private string ObtenerIdTiendaSeleccionada()
        {

            if (ComboTiendas.SelectedItem is ComboBoxItem selectedItem)
            {
                System.Diagnostics.Debug.WriteLine($"Tienda: {selectedItem.Name}");
                return selectedItem.Tag.ToString();
            }

            return "";
        }

    }
}