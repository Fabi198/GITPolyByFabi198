using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.ViewModels;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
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
        private bool _cerrandoListaDeEmpaque = false;

        public Orders()
        {
            InitializeComponent();

            this.DataContext = new OrdersViewModel();

            this.Loaded += Orders_Loaded;
            this.Closing += Window_Closing;
            this.KeyDown += Window_GlobalKeyDown;
        }

        private ListBox[] ObtenerListasCategorias()
        {
            var listas = new List<ListBox>();
            if (ItemsCategorias == null) return listas.ToArray();

            for (int i = 0; i < ItemsCategorias.Items.Count; i++)
            {
                var contenedor = ItemsCategorias.ItemContainerGenerator.ContainerFromIndex(i);
                if (contenedor != null)
                {
                    var lb = EncontrarChildVisual<ListBox>(contenedor);
                    if (lb != null)
                        listas.Add(lb);
                }
            }

            return listas.ToArray();
        }

        private void OnTemaCambiado(bool esOscuro)
        {
            LstAbiertas?.Items.Refresh();
            LstCerradas?.Items.Refresh();

            foreach (var lb in ObtenerListasCategorias())
            {
                lb?.Items.Refresh();
            }
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            ThemeService.Instance.TemaCambiado -= OnTemaCambiado;
            _viewModel.DetenerMonitoreoFlex();
        }

        private void MostrarOverlayAccion(string mensaje)
        {
            TxtMensajeAccion.Text = mensaje;
            PopupAccionEnCurso.IsOpen = true;
        }

        private void OcultarOverlayAccion()
        {
            PopupAccionEnCurso.IsOpen = false;
        }

        // Evita el crash de WPF al colapsar un Expander que tenía un ítem seleccionado/enfocado
        private void ExpCerradas_Collapsed(object sender, RoutedEventArgs e)
        {
            try
            {
                if (LstCerradas != null)
                    LstCerradas.SelectedItem = null;
                Keyboard.ClearFocus();
            }
            catch { }
        }

        private void ExpAbiertas_Collapsed(object sender, RoutedEventArgs e)
        {
            try
            {
                if (LstAbiertas != null)
                    LstAbiertas.SelectedItem = null;
                Keyboard.ClearFocus();
            }
            catch { }
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {
            ThemeService.Instance.TemaCambiado += OnTemaCambiado;
            _viewModel.IniciarMonitoreoFlex();

            try
            {
                await WebPreview.EnsureCoreWebView2Async(null);

                // Desactivamos los carteles nativos en pantalla para que ScriptDialogOpening los acepte en silencio
                WebPreview.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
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
                if (!args.IsSuccess)
                {
                    OcultarOverlayAccion();
                    this.Cursor = Cursors.Arrow;
                    return;
                }

                string urlActual = WebPreview.Source.ToString();
                string idOrdenActual = _viewModel.DetallesActuales?.Id ?? "";

                var resultado = WebViewService.Instance.EvaluarCargaCompleta(urlActual, idOrdenActual);

                if (!string.IsNullOrEmpty(resultado.UrlParaRedirigirForzado))
                {
                    WebPreview.CoreWebView2.Navigate(resultado.UrlParaRedirigirForzado);
                    return;
                }

                // Si venimos de apretar Ctrl+S (cerrar lista de empaque) o el servicio detectó CheckOut,
                // ocultamos el overlay y cerramos la orden automáticamente al terminar de recargar
                if (_cerrandoListaDeEmpaque || resultado.EsCheckOut)
                {
                    _cerrandoListaDeEmpaque = false;
                    OcultarOverlayAccion();
                    string idACerrar = !string.IsNullOrEmpty(resultado.IdOrdenAIdCerrar) ? resultado.IdOrdenAIdCerrar : _idOrdenMain;

                    if (!string.IsNullOrEmpty(idACerrar) && _viewModel.CerrarOrdenLocal(idACerrar))
                    {
                        _ordenCargada = false;
                        System.Diagnostics.Debug.WriteLine($"[AUTO-CIERRE] Orden {idACerrar} cerrada automáticamente tras recargar.");
                    }
                    return;
                }

                WebPreview.Focus();
                if (!string.IsNullOrEmpty(resultado.ScriptParaInyectar))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(resultado.ScriptParaInyectar);
                }

                OcultarOverlayAccion();
                this.Cursor = Cursors.Arrow;
                System.Diagnostics.Debug.WriteLine($"[HOTKEY] Orden {idOrdenActual} lista para ser impresa.");
            };
        }

        private void CoreWebView2_ScriptDialogOpening(object sender, Microsoft.Web.WebView2.Core.CoreWebView2ScriptDialogOpeningEventArgs e)
        {
            // Acepta automáticamente cualquier cartel de confirmación (Aceptar/Cancelar) sin mostrarlo ni pedir Enter
            if (e.Kind == Microsoft.Web.WebView2.Core.CoreWebView2ScriptDialogKind.Confirm)
            {
                e.Accept();
                System.Diagnostics.Debug.WriteLine("[WebView2] Diálogo 'confirm' interceptado y aceptado automáticamente.");
            }
        }

        // EVENTOS DE DOBLE CLICK
        private void LstCerradas_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (LstCerradas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
            }
        }

        private void LstAbiertas_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (LstAbiertas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
            }
        }

        private void LstCategorias_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBox listBoxActivo && listBoxActivo.SelectedItem is OrdenModel ordenSeleccionada)
            {
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
            }
        }

        private bool _sincronizandoSeleccion = false;

        private void LstCategorias_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_sincronizandoSeleccion) return;

            if (sender is ListBox listaActual && listaActual.SelectedItem != null)
            {
                _sincronizandoSeleccion = true;
                try
                {
                    foreach (var lista in ObtenerListasCategorias())
                    {
                        if (lista != null && !ReferenceEquals(lista, listaActual))
                        {
                            lista.SelectedItem = null;
                        }
                    }
                }
                finally
                {
                    _sincronizandoSeleccion = false;
                }
            }
        }

        private void LstCategorias_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Down && e.Key != Key.Up) return;
            if (sender is not ListBox listaActual) return;

            ListBox[] todasLasCategorias = ObtenerListasCategorias();

            int idxLista = Array.IndexOf(todasLasCategorias, listaActual);
            if (idxLista == -1) return;

            if (e.Key == Key.Down && listaActual.SelectedIndex == listaActual.Items.Count - 1)
            {
                for (int i = idxLista + 1; i < todasLasCategorias.Length; i++)
                {
                    if (todasLasCategorias[i] != null && todasLasCategorias[i].Items.Count > 0)
                    {
                        e.Handled = true;
                        todasLasCategorias[i].SelectedIndex = 0;
                        todasLasCategorias[i].ScrollIntoView(todasLasCategorias[i].SelectedItem);
                        var item = (ListBoxItem)todasLasCategorias[i].ItemContainerGenerator.ContainerFromIndex(0);
                        item?.Focus();
                        break;
                    }
                }
            }
            else if (e.Key == Key.Up && listaActual.SelectedIndex == 0)
            {
                for (int i = idxLista - 1; i >= 0; i--)
                {
                    if (todasLasCategorias[i] != null && todasLasCategorias[i].Items.Count > 0)
                    {
                        e.Handled = true;
                        int ultimo = todasLasCategorias[i].Items.Count - 1;
                        todasLasCategorias[i].SelectedIndex = ultimo;
                        todasLasCategorias[i].ScrollIntoView(todasLasCategorias[i].SelectedItem);
                        var item = (ListBoxItem)todasLasCategorias[i].ItemContainerGenerator.ContainerFromIndex(ultimo);
                        item?.Focus();
                        break;
                    }
                }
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
            var etiqueta = _viewModel.DetallesActuales?.Etiqueta;

            if (etiqueta != null && etiqueta.TieneEtiqueta)
            {
                this.Cursor = Cursors.Wait;
                MostrarOverlayAccion("Descargando e imprimiendo etiqueta...");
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
                    OcultarOverlayAccion();
                    this.Cursor = Cursors.Arrow;
                }
            }
        }

        private async void SearchForOrderFromDifferentAccess(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            _cerrandoListaDeEmpaque = false;
            this.Cursor = Cursors.Wait;
            MostrarOverlayAccion($"Cargando orden {idOrden}...");

            try
            {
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
                        WebPreview.CoreWebView2.Navigate(resultado.UrlAjaxCompleta);
                    }
                    else
                    {
                        OcultarOverlayAccion();
                        this.Cursor = Cursors.Arrow;
                    }
                }
                else
                {
                    OcultarOverlayAccion();
                    this.Cursor = Cursors.Arrow;
                    MessageBox.Show("No se pudo procesar la orden o los servicios no están listos.");
                }
            }
            catch (Exception ex)
            {
                OcultarOverlayAccion();
                this.Cursor = Cursors.Arrow;
                MessageBox.Show($"Error al abrir la orden: {ex.Message}");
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
            _viewModel.MostrarVistaGeneral = true;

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
                    e.Handled = true;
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

        private void ComboTiendas_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            // Solo dispara la búsqueda si el desplegable está cerrado (si está abierto, Enter sirve para elegir el ítem)
            if (e.Key == Key.Enter && !ComboTiendas.IsDropDownOpen)
            {
                e.Handled = true;
                ConfirmSelectionButton_Click(ConfirmSelectionButton, new RoutedEventArgs());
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

        private void BtnVistaGeneral_Click(object sender, RoutedEventArgs e)
        {
            _viewModel.MostrarVistaGeneral = true;
        }

        private void BtnVistaCategorias_Click(object sender, RoutedEventArgs e)
        {
            if (_viewModel.CategoriasListas)
            {
                _viewModel.MostrarVistaGeneral = false;
            }
        }

        private void BtnCopiar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button boton && boton.DataContext is OrdenModel orden)
            {
                if (!string.IsNullOrEmpty(orden.Id))
                {
                    Clipboard.SetText(orden.Id);
                    System.Diagnostics.Debug.WriteLine($"[CLIPBOARD] ID copiado: {orden.Id}");
                }
            }
        }

        private async void Window_GlobalKeyDown(object sender, KeyEventArgs e)
        {
            // Validamos si se presionó la combinación CTRL + A
            if ((Keyboard.Modifiers == ModifierKeys.Control) && e.Key == Key.A)
            {
                e.Handled = true;
                System.Diagnostics.Debug.WriteLine("[HOTKEY] Combinación Ctrl+A detectada.");

                if (_ordenCargada)
                {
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
                    MostrarOverlayAccion("Cerrando lista de empaque y orden...");
                    WebPreview.Focus();
                    string resultadoScript = await WebPreview.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.scriptCerrarListaDeEmpaque);
                    System.Diagnostics.Debug.WriteLine($"[JavaScript] Resultado del click: {resultadoScript}");

                    // Si encontró y clickeó el botón "Close Packing List", marcamos la bandera
                    // para que al recargar la página cierre la orden automáticamente
                    if (resultadoScript != null && resultadoScript.Contains("Click ejecutado"))
                    {
                        _cerrandoListaDeEmpaque = true;
                    }
                    else
                    {
                        OcultarOverlayAccion();
                    }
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