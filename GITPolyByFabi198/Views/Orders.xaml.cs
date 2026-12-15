using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.OrderServices;
using GITPolyByFabi198.ViewModels;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System;
using System.Collections.Generic;
using System.ComponentModel;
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
        private OrdersViewModel ViewModel => (OrdersViewModel)DataContext;

        private readonly IWebViewService _webViewService;
        private readonly ILabelService _labelService;
        private readonly IStockService _stockService;
        private readonly IAuthService _authService;
        private readonly IThemeService _themeService;

        private const string UrlHistorialGit = "https://git.gestionresellers.com.ar/modulos/history/index";
        private const string UrlSalesOrdersAddGit = "https://git.gestionresellers.com.ar/modulos/sales_orders/add/";

        private bool _webViewInicializado;
        private bool _webHistorialInicializado;
        private bool _webStockInicializado;
        private bool _webVentaAltaInicializado;

        private string _ultimoArticuloIdHistorial = "";
        private string _articuloIdPendienteStock = "";
        private string _idOrdenMain = "";
        private bool _ordenCargada;
        private bool _cerrandoListaDeEmpaque;
        private bool _sincronizandoSeleccion;
        private string _idOrdenEtiquetaImpresa = "";

        public Orders()
    : this(
        App.Services.CreateOrdersViewModel(),
        App.Services.WebView,
        App.Services.Label,
        App.Services.Stock,
        App.Services.Auth,
        App.Services.Theme)
        {
        }

        internal Orders(
            OrdersViewModel viewModel,
            IWebViewService webViewService,
            ILabelService labelService,
            IStockService stockService,
            IAuthService authService,
            IThemeService themeService)
        {
            InitializeComponent();

            DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            _webViewService = webViewService ?? throw new ArgumentNullException(nameof(webViewService));
            _labelService = labelService ?? throw new ArgumentNullException(nameof(labelService));
            _stockService = stockService ?? throw new ArgumentNullException(nameof(stockService));
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));

            Loaded += Orders_Loaded;
            Closing += Window_Closing;
            KeyDown += Window_GlobalKeyDown;
        }

        // =========================================================================
        // CICLO DE VIDA Y TEMA
        // =========================================================================

        private void OnTemaCambiado(bool esOscuro)
        {
            LstAbiertas?.Items.Refresh();
            LstCerradas?.Items.Refresh();

            foreach (var lb in ObtenerListasCategorias())
                lb?.Items.Refresh();
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            _themeService.TemaCambiado -= OnTemaCambiado;
            ViewModel.DetenerMonitoreoFlex();
        }

        private void MostrarOverlayAccion(string mensaje)
        {
            TxtMensajeAccion.Text = mensaje;
            PopupAccionEnCurso.IsOpen = true;
        }

        private void OcultarOverlayAccion() => PopupAccionEnCurso.IsOpen = false;

        private void ExpCerradas_Collapsed(object sender, RoutedEventArgs e)
        {
            try
            {
                if (LstCerradas != null) LstCerradas.SelectedItem = null;
                Keyboard.ClearFocus();
            }
            catch { }
        }

        private void ExpAbiertas_Collapsed(object sender, RoutedEventArgs e)
        {
            try
            {
                if (LstAbiertas != null) LstAbiertas.SelectedItem = null;
                Keyboard.ClearFocus();
            }
            catch { }
        }

        // =========================================================================
        // INICIALIZACIÓN Y NAVEGACIÓN DE WEBVIEW2 PRINCIPAL
        // =========================================================================

        private void InyectarCookieSessionId(WebView2 webView)
        {
            var cookiesGIT = _authService.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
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
            _themeService.TemaCambiado += OnTemaCambiado;
            ViewModel.IniciarMonitoreoFlex();

            try
            {
                await WebPreview.EnsureCoreWebView2Async(null);
                WebPreview.CoreWebView2.Settings.AreDefaultScriptDialogsEnabled = false;
                WebPreview.CoreWebView2.ScriptDialogOpening += CoreWebView2_ScriptDialogOpening;

                InyectarCookieSessionId(WebPreview);
                _webViewInicializado = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al inicializar el entorno de navegación: {ex.Message}");
                return;
            }

            WebPreview.SourceChanged += async (s, args) =>
            {
                string urlActual = WebPreview.Source?.ToString() ?? "";
                string urlObjetivoAJAX = ViewModel.DetallesActuales?.UrlAjaxCompleta ?? "";

                if (_webViewService.EvaluarCambioOrigen(urlActual, urlObjetivoAJAX, out string scriptLogin))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(scriptLogin);
                }
            };

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {
                if (!args.IsSuccess)
                {
                    OcultarOverlayAccion();
                    Cursor = Cursors.Arrow;
                    return;
                }

                string urlActual = WebPreview.Source?.ToString() ?? "";
                string idOrdenActual = ViewModel.DetallesActuales?.Id ?? "";
                var resultado = _webViewService.EvaluarCargaCompleta(urlActual, idOrdenActual);

                if (!string.IsNullOrEmpty(resultado.UrlParaRedirigirForzado))
                {
                    WebPreview.CoreWebView2.Navigate(resultado.UrlParaRedirigirForzado);
                    return;
                }

                if (_cerrandoListaDeEmpaque || resultado.EsCheckOut)
                {
                    _cerrandoListaDeEmpaque = false;
                    OcultarOverlayAccion();
                    string idACerrar = !string.IsNullOrEmpty(resultado.IdOrdenAIdCerrar) ? resultado.IdOrdenAIdCerrar : _idOrdenMain;

                    if (!string.IsNullOrEmpty(idACerrar) && ViewModel.CerrarOrdenLocal(idACerrar))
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
                Cursor = Cursors.Arrow;
            };
        }

        private void CoreWebView2_ScriptDialogOpening(object sender, CoreWebView2ScriptDialogOpeningEventArgs e)
        {
            if (e.Kind == CoreWebView2ScriptDialogKind.Confirm)
            {
                e.Accept();
            }
        }

        // =========================================================================
        // GESTIÓN CENTRALIZADA DE MODALES OVERLAY
        // =========================================================================

        private void MostrarModalOverlay(UIElement modalOverlay)
        {
            WebPreview.Visibility = Visibility.Collapsed;
            modalOverlay.Visibility = Visibility.Visible;
        }

        private void OcultarModalOverlay(UIElement modalOverlay)
        {
            modalOverlay.Visibility = Visibility.Collapsed;
            WebPreview.Visibility = Visibility.Visible;
        }

        // --- Modal Ayuda ---
        private void BtnAyuda_Click(object sender, RoutedEventArgs e) => MostrarModalOverlay(ModalAyudaOverlay);
        private void CerrarModalAyuda() => OcultarModalOverlay(ModalAyudaOverlay);
        private void BtnCerrarModalAyuda_Click(object sender, RoutedEventArgs e) => CerrarModalAyuda();
        private void ModalAyudaOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => CerrarModalAyuda();
        private void ModalAyudaCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        // --- Modal Búsqueda Semanal (7d) ---
        private void TxtBuscarSemanal_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                EjecutarBusquedaSemanal();
                e.Handled = true;
            }
        }

        private void BtnBuscarSemanal_Click(object sender, RoutedEventArgs e) => EjecutarBusquedaSemanal();

        private void EjecutarBusquedaSemanal()
        {
            string criterio = TxtBuscarSemanal.Text?.Trim();
            if (string.IsNullOrWhiteSpace(criterio))
            {
                MessageBox.Show("Ingresá parte o el total del ID de orden, etiqueta o descripción.",
                                "Buscar en Historial Semanal", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var resultados = ViewModel.BuscarEnHistorialSemanal(criterio);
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
            MostrarModalOverlay(ModalBusquedaSemanalOverlay);
        }

        private void BtnCopiarIdSemanal_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button btn && btn.Tag is string id && !string.IsNullOrWhiteSpace(id))
            {
                Clipboard.SetText(id);
                TxtCopiadoSemanalFeedback.Text = $"✓ ID {id} copiado al portapapeles";
            }
        }

        private void CerrarModalBusquedaSemanal() => OcultarModalOverlay(ModalBusquedaSemanalOverlay);
        private void BtnCerrarModalBusquedaSemanal_Click(object sender, RoutedEventArgs e) => CerrarModalBusquedaSemanal();
        private void ModalBusquedaSemanalOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => CerrarModalBusquedaSemanal();
        private void ModalBusquedaSemanalCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        // =========================================================================
        // MODAL DE 4 SOLAPAS (HISTORIAL / STOCK SEGÚN HISTORIAL / VENTA ALTA / STOCK PRINCIPAL)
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

        private static void ActualizarEstiloBotonSolapa(Button btn, TextBlock txt, bool activa, Brush bgActiva, Brush bgInactiva, Brush fgActiva, Brush fgInactiva)
        {
            btn.ApplyTemplate();
            if (btn.Template.FindName("TabPath", btn) is Path path)
                path.Fill = activa ? bgActiva : bgInactiva;

            txt.Foreground = activa ? fgActiva : fgInactiva;
        }

        private async void BtnHistorial_Click(object sender, RoutedEventArgs e)
        {
            MostrarModalOverlay(ModalHistorialOverlay);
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
                            WebHistorial.Focus();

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
            WebHistorial.Visibility = Visibility.Collapsed;
            WebStockOrden.Visibility = Visibility.Collapsed;
            WebOrdenVentaAlta.Visibility = Visibility.Collapsed;
            PanelStockPrincipal.Visibility = Visibility.Collapsed;
            OcultarModalOverlay(ModalHistorialOverlay);

            if (_webViewInicializado && WebPreview.CoreWebView2 != null && _ordenCargada)
            {
                await Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Render);
                WebPreview.Focus();

                string urlActual = WebPreview.Source?.ToString() ?? "";
                string idOrdenActual = ViewModel.DetallesActuales?.Id ?? "";
                var resultado = _webViewService.EvaluarCargaCompleta(urlActual, idOrdenActual);

                if (!string.IsNullOrEmpty(resultado.ScriptParaInyectar))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(resultado.ScriptParaInyectar);
                }
            }
        }

        private void BtnCerrarModalHistorial_Click(object sender, RoutedEventArgs e) => CerrarModalHistorial();
        private void ModalHistorialOverlay_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => CerrarModalHistorial();
        private void ModalHistorialCard_MouseLeftButtonDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        // =========================================================================
        // EVENTOS DE LISTAS Y NAVEGACIÓN POR CATEGORÍAS
        // =========================================================================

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
                    if (lb != null) listas.Add(lb);
                }
            }

            return listas.ToArray();
        }

        private void LstCerradas_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (LstCerradas.SelectedItem is OrdenModel ordenSeleccionada)
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
        }

        private void LstAbiertas_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (LstAbiertas.SelectedItem is OrdenModel ordenSeleccionada)
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
        }

        private void LstCategorias_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (sender is ListBox listBoxActivo && listBoxActivo.SelectedItem is OrdenModel ordenSeleccionada)
                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
        }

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
                            lista.SelectedItem = null;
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
        // ACCIONES DE ÓRDENES E IMPRESIÓN DE ETIQUETAS
        // =========================================================================

        private void SearchOrderButton_Click(object sender, RoutedEventArgs e)
        {
            string idOrden = OrderIdTextBox.Text.Trim();
            ViewModel.IdTiendaSeleccionada = ObtenerIdTiendaSeleccionada();
            SearchForOrderFromDifferentAccess(idOrden);
        }

        private async void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {
            string idOrdenActual = !string.IsNullOrWhiteSpace(ViewModel.DetallesActuales?.Id)
                ? ViewModel.DetallesActuales.Id
                : _idOrdenMain;

            if (!string.IsNullOrWhiteSpace(idOrdenActual) &&
                string.Equals(_idOrdenEtiquetaImpresa, idOrdenActual, StringComparison.OrdinalIgnoreCase))
            {
                var confirmacion = MessageBox.Show(
                    $"La etiqueta de la orden #{idOrdenActual} ya fue enviada a imprimir.\n\n¿Realmente querés mandarla a imprimir otra vez?",
                    "Etiqueta ya impresa",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (confirmacion != MessageBoxResult.Yes)
                    return;
            }

            if (ViewModel.EsTiendaShopify)
            {
                if (string.IsNullOrWhiteSpace(idOrdenActual))
                {
                    MessageBox.Show("Seleccioná o cargá una orden primero.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                Cursor = Cursors.Wait;
                MostrarOverlayAccion("Iniciando envío en Envia.com...");

                try
                {
                    var (exito, rutaPdf, mensaje) = await ViewModel.ProcesarEtiquetaShopifyEnSegundoPlanoAsync(
                        idOrdenActual,
                        paso => Dispatcher.Invoke(() => MostrarOverlayAccion(paso)));

                    if (!exito || string.IsNullOrWhiteSpace(rutaPdf))
                    {
                        MessageBox.Show(mensaje, "Envia.com", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    MostrarOverlayAccion("Mandando etiqueta a la impresora...");
                    await _labelService.ImprimirPdfLocalAsync(rutaPdf);
                    _idOrdenEtiquetaImpresa = idOrdenActual;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ocurrió un error al generar/imprimir la etiqueta de Envia.com: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    OcultarOverlayAccion();
                    Cursor = Cursors.Arrow;
                }

                return;
            }

            var etiqueta = ViewModel.DetallesActuales?.Etiqueta;
            if (etiqueta != null && etiqueta.TieneEtiqueta)
            {
                Cursor = Cursors.Wait;
                MostrarOverlayAccion("Descargando e imprimiendo etiqueta...");
                try
                {
                    await _labelService.DescargarEtiqueta(
                        etiqueta.UrlDescarga,
                        etiqueta.NumeroEtiqueta,
                        ViewModel.IdTiendaSeleccionada,
                        "",
                        ViewModel.DetallesActuales.Id);

                    _idOrdenEtiquetaImpresa = ViewModel.DetallesActuales.Id;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ocurrió un error al procesar la etiqueta: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    OcultarOverlayAccion();
                    Cursor = Cursors.Arrow;
                }
            }
        }

        private async void SearchForOrderFromDifferentAccess(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            _cerrandoListaDeEmpaque = false;
            _idOrdenEtiquetaImpresa = "";
            Cursor = Cursors.Wait;
            MostrarOverlayAccion($"Cargando orden {idOrden}...");

            try
            {
                OrdenDetails resultado = await ViewModel.BuscarOrden(idOrden, _webViewInicializado);

                if (resultado != null)
                {
                    _ordenCargada = true;
                    _idOrdenMain = resultado.Id;
                    ViewModel.DetallesActuales = resultado;
                    ViewModel.MostrarDetalles = true;

                    if (WebPreview.CoreWebView2 != null && !string.IsNullOrEmpty(resultado.UrlAjaxCompleta))
                    {
                        _webViewService.EstadoActual = FlujoWebView.ProcesandoDespachoAutomatico;
                        WebPreview.CoreWebView2.Navigate(resultado.UrlAjaxCompleta);
                    }
                    else
                    {
                        OcultarOverlayAccion();
                        Cursor = Cursors.Arrow;
                    }
                }
                else
                {
                    OcultarOverlayAccion();
                    Cursor = Cursors.Arrow;
                    MessageBox.Show("No se pudo procesar la orden o los servicios no están listos.");
                }
            }
            catch (Exception ex)
            {
                OcultarOverlayAccion();
                Cursor = Cursors.Arrow;
                MessageBox.Show($"Error al abrir la orden: {ex.Message}");
            }
        }

        private void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.IdTiendaSeleccionada = ObtenerIdTiendaSeleccionada();
            ViewModel.BuscarOrdenesPorTienda();
        }

        private async void ConfirmSearchButton_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.MostrarVistaGeneral = true;
            BuscarOrdenEnListaResult result = ViewModel.BuscarOrdenEnListas();

            if (result == null || result.TodasLasCoincidencias == null || result.TodasLasCoincidencias.Count == 0)
                return;

            if (result.TodasLasCoincidencias.Count > 1)
            {
                string criterio = (ViewModel.TxtSearchOrderOnList ?? "").Trim();
                int cantAbiertas = result.CoincidenciasAbiertas.Count;
                int cantCerradas = result.CoincidenciasCerradas.Count;
                string subtitulo = $"{result.TodasLasCoincidencias.Count} coincidencia(s) para \"{criterio}\" ({cantAbiertas} abiertas, {cantCerradas} cerradas):";

                MostrarModalResultadosBusqueda(result.TodasLasCoincidencias, subtitulo);
                return;
            }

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
                        listBoxItem.Focus();
                    else
                        listaActiva.Focus();
                }, DispatcherPriority.Background);
            }
        }

        // =========================================================================
        // HELPERS VISUALES Y ATAJOS DE TECLADO
        // =========================================================================

        private string ObtenerIdTiendaSeleccionada()
        {
            if (ComboTiendas.SelectedItem is ComboBoxItem selectedItem && selectedItem.Tag != null)
                return selectedItem.Tag.ToString();

            return "";
        }

        private void PropagarScrollMouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Shift)
            {
                e.Handled = true;
                if (sender is ListBox listBox)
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
                if (sender is UIElement uiElemento && VisualTreeHelper.GetParent(uiElemento) is UIElement padreElemento)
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
            if (sender is TextBox textBox && !textBox.IsKeyboardFocusWithin)
            {
                textBox.Focus();
                e.Handled = true;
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
            _authService.ResetSession();

            var mainWindow = new MainWindow();
            mainWindow.Show();
            Close();
        }

        private void BtnVistaGeneral_Click(object sender, RoutedEventArgs e) => ViewModel.MostrarVistaGeneral = true;

        private void BtnVistaCategorias_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.CategoriasListas)
                ViewModel.MostrarVistaGeneral = false;
        }

        private void BtnCopiar_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button boton && boton.DataContext is OrdenModel orden && !string.IsNullOrEmpty(orden.Id))
            {
                Clipboard.SetText(orden.Id);
            }
        }

        private void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.CerrarOrdenLocal(_idOrdenMain);
        }

        private async void Window_GlobalKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (ModalAyudaOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    CerrarModalAyuda();
                    return;
                }

                if (ModalBusquedaSemanalOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    CerrarModalBusquedaSemanal();
                    return;
                }

                if (ModalHistorialOverlay.Visibility == Visibility.Visible)
                {
                    e.Handled = true;
                    CerrarModalHistorial();
                    return;
                }
            }

            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.A)
            {
                e.Handled = true;
                if (_ordenCargada || ViewModel.EsTiendaShopify)
                    BtnEtiqueta_Click(this, new RoutedEventArgs());
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.S)
            {
                e.Handled = true;
                if (_webViewInicializado && WebPreview.CoreWebView2 != null)
                {
                    MostrarOverlayAccion("Cerrando lista de empaque y orden...");
                    WebPreview.Focus();
                    string resultadoScript = await WebPreview.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.scriptCerrarListaDeEmpaque);

                    if (resultadoScript != null && resultadoScript.Contains("Click ejecutado"))
                        _cerrandoListaDeEmpaque = true;
                    else
                        OcultarOverlayAccion();
                }
            }
            else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z)
            {
                e.Handled = true;
                if (_webViewInicializado && WebPreview.CoreWebView2 != null)
                    ViewModel.CerrarOrdenLocal(_idOrdenMain);
            }
        }
    }
}