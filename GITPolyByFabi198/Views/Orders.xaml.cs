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
        private bool _webViewInicializado = false;
        private string _idOrdenMain = "";
        private string _urlOrdenOriginal = null;
        private string _nombreEtiMain = "";
        private string _nombrePestanaFlex = "";
        



        public Orders()
        {
            InitializeComponent();

            this.DataContext = new OrdersViewModel();

            this.Loaded += Orders_Loaded;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            _viewModel.IniciarMonitoreoFlex();
        }

        
        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _viewModel.DetenerMonitoreoFlex();
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {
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
                if (_webViewService.OnSourceChanged(WebPreview.Source.ToString(), _urlOrdenOriginal))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.scriptInyeccionCompleta(App.PerfilActivo.Username, App.PerfilActivo.Password));
                } else
                {
                    string urlDestino = _urlOrdenOriginal;
                    if (string.IsNullOrWhiteSpace(urlDestino)) return;

                    if (!Uri.IsWellFormedUriString(urlDestino, UriKind.Absolute)) return;

                    _urlOrdenOriginal = null;
                    WebPreview.CoreWebView2.Navigate(urlDestino);
                }
            };

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {

                if (!args.IsSuccess) return;

                await Task.Delay(300);

                string urlActual = WebPreview.Source.ToString();
                System.Diagnostics.Debug.WriteLine($"[RADAR LOGIN JS] Resultado de urlActual: {urlActual}");


                var resultado = WebViewService.Instance.OnNavigationCompleted(urlActual, _idOrdenMain);


                if (resultado.EsCheckOut)
                {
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

        private async void SearchOrderButton_Click(object sender, RoutedEventArgs e)
        {
            this.Cursor = Cursors.Wait;
            await Task.Delay(1000);
            this.Cursor = Cursors.Arrow;

            string idOrden = OrderIdTextBox.Text.Trim();
            _viewModel.IdTiendaSeleccionada = ObtenerIdTiendaSeleccionada();
            SearchForOrderFromDifferentAccess(idOrden);

        }

        private async void SearchForOrderFromDifferentAccess(string idOrden)
        {
            OrdenDetails resultado = await _viewModel.BuscarOrden(idOrden, _webViewInicializado);

            if (resultado != null)
            {
                _idOrdenMain = resultado.Id;
                _viewModel.DetallesActuales = resultado;
                _viewModel.MostrarDetalles = true;

                
                if (WebPreview.CoreWebView2 != null && !string.IsNullOrEmpty(resultado.UrlAjaxCompleta))
                {
                    
                    WebPreview.CoreWebView2.Navigate(resultado.UrlAjaxCompleta);
                }
            }
            else
            {
                MessageBox.Show("No se pudo procesar la orden o los servicios no están listos.");
            }
        }

        private async void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_urlDescargaEtiqueta))
            {

                try
                {
                    await _labelService.DescargarEtiqueta(_urlDescargaEtiqueta, _nombreEtiMain, _viewModel.IdTiendaSeleccionada, _nombrePestanaFlex, _idOrdenMain); 
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ocurrió un error al procesar la etiqueta: {ex.Message}",
                                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    this.Cursor = Cursors.Arrow;
                }
            }
        }

        

        // DE ACA PARA ARRIBA ESTA LIMPIO

        

        private async void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            this.Cursor = Cursors.Wait;
            await Task.Delay(2000);
            this.Cursor = Cursors.Arrow;

            _viewModel.BuscarOrdenesPorTienda();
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

        private async void LstCategorias_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is ListBox listBoxActivo && listBoxActivo.SelectedItem is OrdenModel ordenSeleccionada)
            {
                await _viewModel.BuscarOrden(ordenSeleccionada.Id, _webViewInicializado);
            }
        }

        private void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            OrdenModel ordenProcesada = _viewModel.RemoverOrdenDeTodasLasCategorias(_idOrdenMain);

            _viewModel.OrdenesAbiertas.Remove(ordenProcesada);
            _viewModel.OrdenesCerradas.Add(ordenProcesada);


            _idOrdenMain = null;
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

    }
}