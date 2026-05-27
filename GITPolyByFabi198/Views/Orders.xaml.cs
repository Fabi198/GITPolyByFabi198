using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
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
        private bool _ordenCargada = false;



        public Orders()
        {
            InitializeComponent();

            this.DataContext = new OrdersViewModel();

            this.Loaded += Orders_Loaded;
            this.Closing += Window_Closing;
            this.KeyDown += Window_GlobalKeyDown;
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

                WebPreview.CoreWebView2.ScriptDialogOpening += CoreWebView2_ScriptDialogOpening;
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
                string urlActual = WebPreview.Source?.ToString() ?? "";
                string urlObjetivoAJAX = _viewModel.DetallesActuales?.UrlAjaxCompleta ?? "";

                if (WebViewService.Instance.EvaluarCambioOrigen(urlActual, urlObjetivoAJAX, out string scriptLogin))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(scriptLogin);
                }
            };

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {
                if (!args.IsSuccess) return;

                string urlActual = WebPreview.Source.ToString();
                string idOrdenActual = _viewModel.DetallesActuales?.Id ?? "";

                var resultado = WebViewService.Instance.EvaluarCargaCompleta(urlActual, idOrdenActual);

                
                if (!string.IsNullOrEmpty(resultado.UrlParaRedirigirForzado))
                {
                    WebPreview.CoreWebView2.Navigate(resultado.UrlParaRedirigirForzado);
                    return;
                }

                if (resultado.EsCheckOut)
                {
                    if (_viewModel.CerrarOrdenLocal(resultado.IdOrdenAIdCerrar)) { _ordenCargada = false; }
                    return;
                }

                WebPreview.Focus();
                if (!string.IsNullOrEmpty(resultado.ScriptParaInyectar))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(resultado.ScriptParaInyectar);
                }

                System.Diagnostics.Debug.WriteLine($"[HOTKEY] Orden {idOrdenActual} lista para ser impresa.");
            };

        }

        private void CoreWebView2_ScriptDialogOpening(object sender, Microsoft.Web.WebView2.Core.CoreWebView2ScriptDialogOpeningEventArgs e)
        {
            // Si el cartel que se abre es de tipo Confirm (el que tiene Aceptar/Cancelar)
            if (e.Kind == Microsoft.Web.WebView2.Core.CoreWebView2ScriptDialogKind.Confirm)
            {
                // Le mandamos el "Aceptar" de manera automática
                //e.Accept();
                // Marcamos el evento como manejado para que el WebView2 no muestre nada en pantalla
                System.Diagnostics.Debug.WriteLine("[WebView2] Dialogo 'confirm' interceptado y aceptado automáticamente.");
            }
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

        private async void SearchForOrderFromDifferentAccess(string idOrden)
        {

            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            OrdenDetails resultado = await _viewModel.BuscarOrden(idOrden, _webViewInicializado);

            if (resultado != null)
            {
                _ordenCargada = true;
                _idOrdenMain = resultado.Id;
                _urlOrdenOriginal = resultado.UrlAjaxCompleta;
                _viewModel.DetallesActuales = resultado;
                _viewModel.MostrarDetalles = true;


                if (WebPreview.CoreWebView2 != null && !string.IsNullOrEmpty(resultado.UrlAjaxCompleta))
                {
                    WebViewService.Instance.EstadoActual = FlujoWebView.ProcesandoDespachoAutomatico;

                    System.Diagnostics.Debug.WriteLine($"[NEXO] Disparando despacho automatizado para la orden {idOrden}");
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

        private async void ConfirmSearchButton_Click(object sender, RoutedEventArgs e)
        {
            BuscarOrdenEnListaResult result = _viewModel.BuscarOrdenEnListas();

            if (result != null && result.OrdenEncontrada != null && !string.IsNullOrEmpty(result.OrdenEncontrada.Id))
            {
           
                ListBox listaActiva = result.EsAbierta ? LstAbiertas : LstCerradas;

                listaActiva.SelectedItem = result.OrdenEncontrada;

                listaActiva.ScrollIntoView(result.OrdenEncontrada);
                listaActiva.UpdateLayout();

                
                await Dispatcher.InvokeAsync(() =>
                {
                    var listBoxItem = (ListBoxItem)listaActiva.ItemContainerGenerator.ContainerFromItem(result.OrdenEncontrada);

                    if (listBoxItem != null)
                    {
                        listBoxItem.Focus();
                        System.Diagnostics.Debug.WriteLine($"[UI] Foco físico asignado con éxito a la orden: {result.OrdenEncontrada.Id}");
                    }
                    else
                    {
                        listaActiva.Focus();
                        System.Diagnostics.Debug.WriteLine("[UI Warning] El contenedor visual falló, se dio foco general a la lista.");
                    }
                }, DispatcherPriority.Background);
            }
        }

        private void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            /*
            OrdenModel ordenProcesada = _viewModel.RemoverOrdenDeTodasLasCategorias(_idOrdenMain);

            _viewModel.OrdenesAbiertas.Remove(ordenProcesada);
            _viewModel.OrdenesCerradas.Add(ordenProcesada);

            _ordenCargada = false;
            _idOrdenMain = null;
            */
            _viewModel.CerrarOrdenLocal(_idOrdenMain);
        }


        // OTROS METODOS
        private string ObtenerIdTiendaSeleccionada()
        {

            if (ComboTiendas.SelectedItem is ComboBoxItem selectedItem)
            {
                System.Diagnostics.Debug.WriteLine($"Tienda: {selectedItem.Name}");
                return selectedItem.Tag.ToString();
            }

            return "";
        }

        private void PropagarScrollMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Shift)
            {
                e.Handled = true;

                ListBox listBox = sender as ListBox;
                if (listBox != null)
                {
                    
                    var scrollViewer = EncontrarChildVisual<ScrollViewer>(listBox);
                    if (scrollViewer != null)
                    {
                        
                        if (e.Delta > 0)
                        {
                            scrollViewer.LineLeft();
                            scrollViewer.LineLeft();
                        }
                        else
                        {
                            scrollViewer.LineRight();
                            scrollViewer.LineRight();
                        }
                    }
                }
                return;
            }

            
            if (!e.Handled)
            {
                e.Handled = true;
                var UIElemento = (UIElement)sender;
                var padreElemento = System.Windows.Media.VisualTreeHelper.GetParent(UIElemento) as UIElement;

                if (padreElemento != null)
                {
                    var eventoClonado = new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta)
                    {
                        RoutedEvent = UIElement.MouseWheelEvent,
                        Source = sender
                    };
                    padreElemento.RaiseEvent(eventoClonado);
                }
            }
        }

        private T EncontrarChildVisual<T>(DependencyObject padre) where T : DependencyObject
        {
            if (padre == null) return null;

            for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(padre); i++)
            {
                var hijo = System.Windows.Media.VisualTreeHelper.GetChild(padre, i);
                if (hijo is T resultado) return resultado;

                var encontrarProfundo = EncontrarChildVisual<T>(hijo);
                if (encontrarProfundo != null) return encontrarProfundo;
            }
            return null;
        }

        private void TextBox_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox != null)
            {
                if (!textBox.IsKeyboardFocusWithin)
                {
                    textBox.Focus();
                    e.Handled = true; // Permite que el cursor se clave en las letras y te deje pintar
                }
            }
        }

        private void TxtSearchOrder_KeyDown(object sender, KeyEventArgs e)
        {
            
            if (e.Key == Key.Enter)
            {
                
                e.Handled = true;

                
                SearchOrderButton_Click(SearchOrderButton, new RoutedEventArgs());
            }
        }

        private void TxtSearchOrderOnList_KeyDown(object sender, KeyEventArgs e)
        {
            
            if (e.Key == Key.Enter)
            {
                
                e.Handled = true;

                
                ConfirmSearchButton_Click(SearchOrderOnListButton, new RoutedEventArgs());
            }
        }

        private void BtnLogout_Click(object sender, RoutedEventArgs e)
        {
            App.PerfilActivo = null;

            MainWindow mainWindow = new MainWindow();
            mainWindow.Show();

            Window.GetWindow(this)?.Close();
        }

        private async void BtnCopiar_Click(object sender, RoutedEventArgs e)
        {

            if (sender is Button boton && boton.DataContext is OrdenModel orden)
            {
                
                string idOrden = orden.Id;

                if (!string.IsNullOrEmpty(idOrden))
                {
                    this.Cursor = Cursors.Wait;
                    DependencyObject elementoVisual = boton;
                    while (elementoVisual != null && !(elementoVisual is ListBoxItem))
                    {
                        elementoVisual = VisualTreeHelper.GetParent(elementoVisual);
                    }
                    await Task.Delay(1000);
                    if (elementoVisual is ListBoxItem itemLista)
                    {
                        itemLista.IsSelected = true;

                        itemLista.Focus();
                    }
                    this.Cursor = Cursors.Arrow;



                    _viewModel.IdTiendaSeleccionada = ObtenerIdTiendaSeleccionada();
                    SearchForOrderFromDifferentAccess(idOrden);
                }
            }
        }

        private void BtnCopiar_MouseEnter(object sender, MouseEventArgs e)
        {
            if (sender is Button boton && boton.DataContext is OrdenModel orden)
            {
                string textoLargo = orden.TextoCompleto;
                if (!string.IsNullOrEmpty(textoLargo))
                {
                    Clipboard.SetText(textoLargo);
                }
            }
        }

        private async void Window_GlobalKeyDown(object sender, KeyEventArgs e)
        {
            // Validamos si se presionó la combinación CTRL + A
            if ((Keyboard.Modifiers == ModifierKeys.Control) && e.Key == Key.A)
            {
                // Marcamos el evento como manejado para que no interfiera con componentes nativos (como seleccionar texto en un textbox)
                e.Handled = true;

                System.Diagnostics.Debug.WriteLine("[HOTKEY] Combinación Ctrl+A detectada.");

                // Solo ejecutamos si la orden terminó de cargar su proceso web
                if (_ordenCargada)
                {
                    // Reutilizamos la lógica del botón pasándole parámetros vacíos de evento
                    BtnEtiqueta_Click(this, new RoutedEventArgs());
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("[HOTKEY Warning] No se puede imprimir: la etiqueta u orden sigue cargando.");
                }
            }

            if ((Keyboard.Modifiers == ModifierKeys.Control) && e.Key == Key.S)
            {
                e.Handled = true;
                System.Diagnostics.Debug.WriteLine("[HOTKEY] Combinación Ctrl+S detectada para cerrar lista de empaque.");

                if (_webViewInicializado && WebPreview.CoreWebView2 != null)
                {
                    WebPreview.Focus();
                    string resultadoScript = await WebPreview.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.scriptCerrarListaDeEmpaque);
                    System.Diagnostics.Debug.WriteLine($"[JavaScript] Resultado del click: {resultadoScript}");
                }
            }

            if ((Keyboard.Modifiers == ModifierKeys.Control) && e.Key == Key.Z)
            {
                e.Handled = true;
                System.Diagnostics.Debug.WriteLine("[HOTKEY] Combinación Ctrl+Z detectada para cerrar orden.");

                if (_webViewInicializado && WebPreview.CoreWebView2 != null)
                {
                    _viewModel.CerrarOrdenLocal(_idOrdenMain);
                }
            }
        }
    }
}