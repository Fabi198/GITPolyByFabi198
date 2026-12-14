using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.ViewModels;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GITPolyByFabi198.Views
{
    public partial class Orders : Window
    {
        private OrdersViewModel _viewModel => (OrdersViewModel)this.DataContext;
        private readonly WebViewService _webViewService = WebViewService.Instance;
        private readonly LabelService _labelService = new LabelService();
        private readonly StockService _stockService = new StockService();
        private string _urlDescargaEtiqueta = string.Empty;
        private string _urlOrdenOriginal = "";
        private bool _webViewInicializado = false;

        // Estado del Modal de 4 Solapas (Historial / Stock según Historial / Venta Alta / Stock Principal)
        private bool _webHistorialInicializado = false;
        private bool _webStockInicializado = false;
        private bool _webVentaAltaInicializado = false;

        private const string UrlHistorialGit = "https://git.gestionresellers.com.ar/modulos/history/index";
        private const string UrlSalesOrdersAddGit = "https://git.gestionresellers.com.ar/modulos/sales_orders/add/";

        private string _ultimoArticuloIdHistorial = "";
        private string _articuloIdPendienteStock = "";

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

        private void InyectarCookieSessionId(Microsoft.Web.WebView2.Wpf.WebView2 webView)
        {
            var cookiesGIT = AuthService.Instance.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
            string sessionIdValue = cookiesGIT["session_id"]?.Value;

            if (!string.IsNullOrEmpty(sessionIdValue))
            {
                var cookieManager = webView.CoreWebView2.CookieManager;
                var chromiumCookie = cookieManager.CreateCookie("session_id", sessionIdValue, "git.gestionresellers.com.ar", "/");
                cookieManager.AddOrUpdateCookie(chromiumCookie);
            }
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

                InyectarCookieSessionId(WebPreview);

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
            if (e.Kind == Microsoft.Web.WebView2.Core.CoreWebView2ScriptDialogKind.Confirm)
            {
                e.Accept();
                System.Diagnostics.Debug.WriteLine("[WebView2] Diálogo 'confirm' interceptado y aceptado automáticamente.");
            }
        }

        // =========================================================================
        // MODAL DE 4 SOLAPAS (HISTORIAL / STOCK SEGÚN HISTORIAL / ORDEN VENTA ALTA / STOCK PRINCIPAL)
        // =========================================================================

        private void SeleccionarSolapaModal(int indice)
        {
            PanelWebHistorial.Visibility = indice == 0 ? Visibility.Visible : Visibility.Collapsed;
            WebHistorial.Visibility = indice == 0 ? Visibility.Visible : Visibility.Collapsed;

            PanelWebStock.Visibility = indice == 1 ? Visibility.Visible : Visibility.Collapsed;
            WebStockOrden.Visibility = indice == 1 ? Visibility.Visible : Visibility.Collapsed;

            PanelWebVentaAlta.Visibility = indice == 2 ? Visibility.Visible : Visibility.Collapsed;
            WebOrdenVentaAlta.Visibility = indice == 2 ? Visibility.Visible : Visibility.Collapsed;

            PanelStockPrincipal.Visibility = indice == 3 ? Visibility.Visible : Visibility.Collapsed;

            Panel.SetZIndex(BtnTabModalHistorial, indice == 0 ? 2 : 1);
            Panel.SetZIndex(BtnTabModalStock, indice == 1 ? 2 : 1);
            Panel.SetZIndex(BtnTabModalVentaAlta, indice == 2 ? 2 : 1);
            Panel.SetZIndex(BtnTabModalStockPrincipal, indice == 3 ? 2 : 1);

            var brushActivo = (Brush)FindResource("BgCardBrush");
            var brushInactivo = (Brush)FindResource("BgTabInactiveBrush");
            var textActivo = (Brush)FindResource("TextPrimaryBrush");
            var textInactivo = (Brush)FindResource("TextMutedBrush");

            ActualizarEstiloBotonSolapa(BtnTabModalHistorial, TxtTabModalHistorial, indice == 0, brushActivo, brushInactivo, textActivo, textInactivo);

            Brush brushStock = BtnTabModalStock.IsEnabled
                ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"))
                : textInactivo;
            ActualizarEstiloBotonSolapa(BtnTabModalStock, TxtTabModalStock, indice == 1, brushActivo, brushInactivo, brushStock, brushStock);

            ActualizarEstiloBotonSolapa(BtnTabModalVentaAlta, TxtTabModalVentaAlta, indice == 2, brushActivo, brushInactivo, textActivo, textInactivo);
            ActualizarEstiloBotonSolapa(BtnTabModalStockPrincipal, TxtTabModalStockPrincipal, indice == 3, brushActivo, brushInactivo, textActivo, textInactivo);
        }

        private void ActualizarEstiloBotonSolapa(Button btn, TextBlock txt, bool activa, Brush bgActiva, Brush bgInactiva, Brush fgActiva, Brush fgInactiva)
        {
            btn.ApplyTemplate();
            if (btn.Template.FindName("TabPath", btn) is Path path)
            {
                path.Fill = activa ? bgActiva : bgInactiva;
            }
            txt.Foreground = activa ? fgActiva : fgInactiva;
        }

        private async void BtnHistorial_Click(object sender, RoutedEventArgs e)
        {
            WebPreview.Visibility = Visibility.Collapsed;
            ModalHistorialOverlay.Visibility = Visibility.Visible;

            await AbrirSolapaHistorialAsync();
        }

        private async Task AbrirSolapaHistorialAsync()
        {
            SeleccionarSolapaModal(0);

            try
            {
                if (!_webHistorialInicializado)
                {
                    await WebHistorial.EnsureCoreWebView2Async(null);
                    InyectarCookieSessionId(WebHistorial);

                    WebHistorial.CoreWebView2.NavigationCompleted += async (s, args) =>
                    {
                        if (!args.IsSuccess) return;

                        if (PanelWebHistorial.Visibility == Visibility.Visible)
                        {
                            WebHistorial.Focus();
                        }

                        string rawJson = await WebHistorial.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.ScriptHistorialYExtraerArticuloId);
                        string articuloId = JsonSerializer.Deserialize<string>(rawJson) ?? "";

                        if (!string.IsNullOrWhiteSpace(articuloId) && articuloId != _ultimoArticuloIdHistorial)
                        {
                            _ultimoArticuloIdHistorial = articuloId;
                            _articuloIdPendienteStock = articuloId;

                            BtnTabModalStock.IsEnabled = true;
                            DotTabStock.Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));
                            TxtTabModalStock.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10B981"));

                            BadgeArticuloDetectado.Visibility = Visibility.Visible;
                            TxtArticuloDetectado.Text = $"Artículo ID: {articuloId}";

                            TxtStockPrincipalId.Text = articuloId;

                            await PrepararYConsultarStockAsync(articuloId);
                        }
                    };

                    _webHistorialInicializado = true;
                }

                WebHistorial.CoreWebView2.Navigate(UrlHistorialGit);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar el historial: {ex.Message}", "Error WebView", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private async Task PrepararYConsultarStockAsync(string articuloId)
        {
            if (string.IsNullOrWhiteSpace(articuloId)) return;

            try
            {
                if (!_webStockInicializado)
                {
                    await WebStockOrden.EnsureCoreWebView2Async(null);
                    InyectarCookieSessionId(WebStockOrden);

                    WebStockOrden.CoreWebView2.NavigationCompleted += async (s, args) =>
                    {
                        if (!args.IsSuccess || string.IsNullOrWhiteSpace(_articuloIdPendienteStock)) return;

                        string idABuscar = _articuloIdPendienteStock;
                        _articuloIdPendienteStock = "";

                        await WebStockOrden.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.GenerarScriptBuscarStockPorId(idABuscar));
                    };

                    _webStockInicializado = true;
                }

                _articuloIdPendienteStock = articuloId;
                WebStockOrden.CoreWebView2.Navigate(UrlSalesOrdersAddGit);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Stock Historial Error] {ex.Message}");
            }
        }

        private async void BtnTabModalHistorial_Click(object sender, RoutedEventArgs e)
        {
            SeleccionarSolapaModal(0);
            if (_webHistorialInicializado && WebHistorial.CoreWebView2 != null)
            {
                WebHistorial.Focus();
                await WebHistorial.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.ScriptFocusHistorial);
            }
        }

        private void BtnTabModalStock_Click(object sender, RoutedEventArgs e)
        {
            if (!BtnTabModalStock.IsEnabled) return;
            SeleccionarSolapaModal(1);
            WebStockOrden.Focus();
        }

        private async void BtnTabModalVentaAlta_Click(object sender, RoutedEventArgs e)
        {
            SeleccionarSolapaModal(2);

            try
            {
                if (!_webVentaAltaInicializado)
                {
                    await WebOrdenVentaAlta.EnsureCoreWebView2Async(null);
                    InyectarCookieSessionId(WebOrdenVentaAlta);

                    WebOrdenVentaAlta.CoreWebView2.NavigationCompleted += async (s, args) =>
                    {
                        if (!args.IsSuccess || PanelWebVentaAlta.Visibility != Visibility.Visible) return;

                        WebOrdenVentaAlta.Focus();
                        await WebOrdenVentaAlta.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.ScriptInitVentaAlta);
                    };

                    _webVentaAltaInicializado = true;
                    WebOrdenVentaAlta.CoreWebView2.Navigate(UrlSalesOrdersAddGit);
                }
                else if (WebOrdenVentaAlta.CoreWebView2 != null)
                {
                    WebOrdenVentaAlta.Focus();
                    await WebOrdenVentaAlta.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.ScriptFocusBuscarArticulo);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar Orden de Venta Alta: {ex.Message}", "Error WebView", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void BtnTabModalStockPrincipal_Click(object sender, RoutedEventArgs e)
        {
            SeleccionarSolapaModal(3);
            TxtStockPrincipalId.Focus();
            TxtStockPrincipalId.SelectAll();
        }

        private void TxtStockPrincipalId_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                BtnBuscarStockPrincipal_Click(BtnBuscarStockPrincipal, new RoutedEventArgs());
            }
        }

        private void TxtBuscarSemanal_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                EjecutarBusquedaSemanal();
                e.Handled = true;
            }
        }

        private void BtnBuscarSemanal_Click(object sender, RoutedEventArgs e)
        {
            EjecutarBusquedaSemanal();
        }

        private void EjecutarBusquedaSemanal()
        {
            string criterio = TxtBuscarSemanal.Text?.Trim();
            if (string.IsNullOrWhiteSpace(criterio))
            {
                MessageBox.Show("Ingresá parte o el total del ID de orden, etiqueta o descripción.",
                                "Buscar en Historial Semanal", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var resultados = _viewModel.BuscarEnHistorialSemanal(criterio);

            if (resultados == null || resultados.Count == 0)
            {
                MessageBox.Show($"No se encontró ninguna orden cerrada en los últimos 7 días que coincida con: '{criterio}'.",
                                "Sin resultados", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            MostrarModalResultadosBusqueda(resultados, $"{resultados.Count} coincidencia(s) en últimos 7 días para \"{criterio}\":");
        }

        private void MostrarModalResultadosBusqueda(IEnumerable<OrdenModel> resultados, string subtitulo)
        {
            LstResultadosSemanal.ItemsSource = resultados;
            TxtSubtituloBusquedaSemanal.Text = subtitulo;
            TxtCopiadoSemanalFeedback.Text = "";

            WebPreview.Visibility = Visibility.Collapsed;
            ModalBusquedaSemanalOverlay.Visibility = Visibility.Visible;
        }

        private void BtnCopiarIdSemanal_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id && !string.IsNullOrWhiteSpace(id))
            {
                Clipboard.SetText(id);
                TxtCopiadoSemanalFeedback.Text = $"✓ ID {id} copiado al portapapeles";
            }
        }

        private void CerrarModalBusquedaSemanal()
        {
            ModalBusquedaSemanalOverlay.Visibility = Visibility.Collapsed;
            WebPreview.Visibility = Visibility.Visible;
        }

        private void BtnCerrarModalBusquedaSemanal_Click(object sender, RoutedEventArgs e)
        {
            CerrarModalBusquedaSemanal();
        }

        private void ModalBusquedaSemanalOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            CerrarModalBusquedaSemanal();
        }

        private void ModalBusquedaSemanalCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Evita que los clics dentro de la tarjeta cierren el overlay
            e.Handled = true;
        }

        private async void BtnBuscarStockPrincipal_Click(object sender, RoutedEventArgs e)
        {
            string idArticulo = TxtStockPrincipalId.Text.Trim();
            if (string.IsNullOrEmpty(idArticulo)) return;

            BtnBuscarStockPrincipal.IsEnabled = false;
            TxtStockPrincipalEstado.Text = "Consultando stock y estados de órdenes...";

            try
            {
                var res = await _stockService.ConsultarStockPrincipalAsync(idArticulo);

                TxtPrincipalFisico.Text = res.Fisico.ToString();
                TxtPrincipalComprometido.Text = res.Comprometido.ToString();
                TxtPrincipalDisponible.Text = res.Disponible.ToString();
                TxtPrincipalOC.Text = res.OC.ToString();
                TxtPrincipalProyectado.Text = res.Proyectado.ToString();

                ItemsComprometidosPrincipal.ItemsSource = res.FilasComprometidos;

                TxtTotalFisicosSinOrden.Text = res.FisicosSinOrden.ToString();
                TxtTotalComprometidosEnOrdenes.Text = res.ComprometidosYEnOrdenes.ToString();

                TxtStockPrincipalEstado.Text = res.NombreArticulo;
            }
            catch (Exception ex)
            {
                TxtStockPrincipalEstado.Text = "";
                MessageBox.Show($"Error al consultar Stock Principal: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                BtnBuscarStockPrincipal.IsEnabled = true;
            }
        }

        private async void CerrarModalHistorial()
        {
            ModalHistorialOverlay.Visibility = Visibility.Collapsed;
            WebHistorial.Visibility = Visibility.Collapsed;
            WebStockOrden.Visibility = Visibility.Collapsed;
            WebOrdenVentaAlta.Visibility = Visibility.Collapsed;
            PanelStockPrincipal.Visibility = Visibility.Collapsed;

            WebPreview.Visibility = Visibility.Visible;

            if (_webViewInicializado && WebPreview.CoreWebView2 != null && _ordenCargada)
            {
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                WebPreview.Focus();

                string urlActual = WebPreview.Source?.ToString() ?? "";
                string idOrdenActual = _viewModel.DetallesActuales?.Id ?? "";
                var resultado = WebViewService.Instance.EvaluarCargaCompleta(urlActual, idOrdenActual);

                if (!string.IsNullOrEmpty(resultado.ScriptParaInyectar))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(resultado.ScriptParaInyectar);
                }
            }
        }

        private void BtnCerrarModalHistorial_Click(object sender, RoutedEventArgs e)
        {
            CerrarModalHistorial();
        }

        private void ModalHistorialOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            CerrarModalHistorial();
        }

        private void ModalHistorialCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }

        // =========================================================================
        // EVENTOS DE DOBLE CLICK
        // =========================================================================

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

        // =========================================================================
        // EVENTOS DE CLICK Y NAVEGACIÓN DE ÓRDENES
        // =========================================================================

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
            // FLUJO SHOPIFY (279) -> ENVIACOM EN SEGUNDO PLANO (sin abrir WebPreview)
            if (_viewModel.EsTiendaShopify)
            {
                string idOrden = !string.IsNullOrWhiteSpace(_viewModel.DetallesActuales?.Id)
                    ? _viewModel.DetallesActuales.Id
                    : _idOrdenMain;

                if (string.IsNullOrWhiteSpace(idOrden))
                {
                    MessageBox.Show("Seleccioná o cargá una orden primero.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                this.Cursor = Cursors.Wait;
                MostrarOverlayAccion("Iniciando envío en Envia.com...");

                try
                {
                    var (exito, rutaPdf, mensaje) = await _viewModel.ProcesarEtiquetaShopifyEnSegundoPlanoAsync(
                        idOrden,
                        paso => Dispatcher.Invoke(() => MostrarOverlayAccion(paso))
                    );

                    if (!exito || string.IsNullOrWhiteSpace(rutaPdf))
                    {
                        OcultarOverlayAccion();
                        MessageBox.Show(mensaje, "Envia.com", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    MostrarOverlayAccion("Mandando etiqueta a la impresora...");
                    await _labelService.ImprimirPdfLocalAsync(rutaPdf);

                    OcultarOverlayAccion();
                }
                catch (Exception ex)
                {
                    OcultarOverlayAccion();
                    MessageBox.Show($"Ocurrió un error al generar/imprimir la etiqueta de Envia.com: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    OcultarOverlayAccion();
                    this.Cursor = Cursors.Arrow;
                }

                return;
            }

            // FLUJO MERCADOLIBRE / OCASA / FLEX (comportamiento actual)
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

            if (result == null || result.TodasLasCoincidencias == null || result.TodasLasCoincidencias.Count == 0)
                return;

            // Si hay múltiples coincidencias (por ID parcial o por etiqueta), las mostramos todas en el modal
            if (result.TodasLasCoincidencias.Count > 1)
            {
                string criterio = (_viewModel.TxtSearchOrderOnList ?? "").Trim();
                int cantAbiertas = result.CoincidenciasAbiertas.Count;
                int cantCerradas = result.CoincidenciasCerradas.Count;
                string subtitulo = $"{result.TodasLasCoincidencias.Count} coincidencia(s) para \"{criterio}\" ({cantAbiertas} abiertas, {cantCerradas} cerradas):";

                MostrarModalResultadosBusqueda(result.TodasLasCoincidencias, subtitulo);
                return;
            }

            // Si hay exactamente 1 coincidencia, mantenemos el foco directo en la lista correspondiente
            if (result.OrdenEncontrada != null && !string.IsNullOrEmpty(result.OrdenEncontrada.Id))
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

        // =========================================================================
        // OTROS MÉTODOS Y HOTKEYS
        // =========================================================================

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
                var padreElemento = VisualTreeHelper.GetParent(UIElemento) as UIElement;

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

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(padre); i++)
            {
                var hijo = VisualTreeHelper.GetChild(padre, i);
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

        // =========================================================================
        // MODAL DE AYUDA / GUÍA RÁPIDA
        // =========================================================================

        private void BtnAyuda_Click(object sender, RoutedEventArgs e)
        {
            WebPreview.Visibility = Visibility.Collapsed;
            ModalAyudaOverlay.Visibility = Visibility.Visible;
        }

        private void CerrarModalAyuda()
        {
            ModalAyudaOverlay.Visibility = Visibility.Collapsed;
            WebPreview.Visibility = Visibility.Visible;
        }

        private void BtnCerrarModalAyuda_Click(object sender, RoutedEventArgs e)
        {
            CerrarModalAyuda();
        }

        private void ModalAyudaOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            CerrarModalAyuda();
        }

        private void ModalAyudaCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
        }

        private async void Window_GlobalKeyDown(object sender, KeyEventArgs e)
        {

            if (e.Key == Key.Escape && ModalAyudaOverlay.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                CerrarModalAyuda();
                return;
            }

            if (e.Key == Key.Escape && ModalBusquedaSemanalOverlay.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                CerrarModalBusquedaSemanal();
                return;
            }

            // Cerrar modal de historial con Escape si está abierto
            if (e.Key == Key.Escape && ModalHistorialOverlay.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                CerrarModalHistorial();
                return;
            }

            // Validamos si se presionó la combinación CTRL + A
            if ((Keyboard.Modifiers == ModifierKeys.Control) && e.Key == Key.A)
            {
                e.Handled = true;
                System.Diagnostics.Debug.WriteLine("[HOTKEY] Combinación Ctrl+A detectada.");

                if (_ordenCargada || _viewModel.EsTiendaShopify)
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