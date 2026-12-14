using CommunityToolkit.Mvvm.ComponentModel;
using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.Services.ConfigServices;
using GITPolyByFabi198.Services.EnviaServices;
using GITPolyByFabi198.Services.GITServices;
using GITPolyByFabi198.Services.GoogleServices;
using GITPolyByFabi198.Services.LabelServices;
using GITPolyByFabi198.Services.OrderServices;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace GITPolyByFabi198.ViewModels
{
    public partial class OrdersViewModel : ObservableObject
    {
        private readonly IGoogleService _googleService;
        private readonly IAuthService _authService;
        private readonly IOrdersService _ordersService;
        private readonly ILabelService _labelService;
        private readonly IEnviaService _enviaService;
        private readonly IConfigurationService _configService;
        private readonly ICategoryClassifier _categoryClassifier;
        private readonly IWeeklyHistoryRepository _historyRepository;
        private readonly DispatcherTimer _timerFlexEnVivo;

        private bool _isScanningTask1Active = false;
        private bool _procesandoBusquedaExterna = false;
        private CancellationTokenSource _ctsEscaneoTienda;

        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new();
        private readonly Dictionary<string, OrdenModel> _ordenesAbiertasPorId = new();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new();
        private readonly Dictionary<string, OrdenModel> _ordenesCerradasPorId = new();

        public ObservableCollection<CategoriaGrupo> CategoriasAgrupadas { get; set; } = new();

        public bool ProcesandoBusquedaExterna
        {
            get => _procesandoBusquedaExterna;
            set => _procesandoBusquedaExterna = value;
        }

        public OrdenModel OrdenSeleccionada { get; set; }
        public ICommand ProcesarEtiquetaCommand { get; }

        [ObservableProperty]
        public OrdenDetails _detallesActuales;

        [ObservableProperty]
        public bool _mostrarDetalles;

        [ObservableProperty]
        public bool _mostrarProgressBar;

        [ObservableProperty]
        public string _txtEstadoCarga;

        [ObservableProperty]
        private string _idTiendaSeleccionada = "";

        [ObservableProperty]
        private string _txtSearchOrderOnList = "";

        [ObservableProperty]
        private bool _isExpAbiertasExpanded;

        [ObservableProperty]
        private bool _isExpCerradasExpanded;

        [ObservableProperty]
        private OrdenModel _selectedOrdenAbierta;

        [ObservableProperty]
        private OrdenModel _selectedOrdenCerrada;

        [ObservableProperty]
        private string _descripcion = "Cargando...";

        [ObservableProperty]
        private string _etiqueta = "Buscando...";

        [ObservableProperty]
        private bool _mostrarVistaGeneral = true;

        [ObservableProperty]
        private bool _categoriasListas = false;

        [ObservableProperty]
        private string _nombrePerfilActivo = "Usuario";

        [ObservableProperty]
        private string _inicialPerfilActivo = "U";

        [ObservableProperty]
        private string _avatarUrlPerfilActivo = "";

        [ObservableProperty]
        private bool _esBetaTester = false;

        public bool EsTiendaShopify => string.Equals(IdTiendaSeleccionada, "279", StringComparison.OrdinalIgnoreCase);

        public ConcurrentQueue<string> ColaIdsParaEnriquecer { get; } = new();

        public OrdersViewModel()
            : this(
                GoogleService.Instance,
                AuthService.Instance,
                new OrdersService(),
                new LabelService(),
                new EnviaService(),
                new ConfigurationService(),
                new CategoryClassifier(),
                new WeeklyHistoryRepository())
        {
        }

        public OrdersViewModel(
            IGoogleService googleService,
            IAuthService authService,
            IOrdersService ordersService,
            ILabelService labelService,
            IEnviaService enviaService,
            IConfigurationService configService,
            ICategoryClassifier categoryClassifier,
            IWeeklyHistoryRepository historyRepository)
        {
            _googleService = googleService ?? throw new ArgumentNullException(nameof(googleService));
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _ordersService = ordersService ?? throw new ArgumentNullException(nameof(ordersService));
            _labelService = labelService ?? throw new ArgumentNullException(nameof(labelService));
            _enviaService = enviaService ?? throw new ArgumentNullException(nameof(enviaService));
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _categoryClassifier = categoryClassifier ?? throw new ArgumentNullException(nameof(categoryClassifier));
            _historyRepository = historyRepository ?? throw new ArgumentNullException(nameof(historyRepository));

            CargarHistorialInicial();

            _timerFlexEnVivo = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(15)
            };
            _timerFlexEnVivo.Tick += TimerFlexEnVivo_Tick;

            CargarPerfilActivo();
        }

        private void CargarPerfilActivo()
        {
            if (App.PerfilActivo == null) return;

            NombrePerfilActivo = !string.IsNullOrWhiteSpace(App.PerfilActivo.Nombre)
                ? App.PerfilActivo.Nombre
                : (!string.IsNullOrWhiteSpace(App.PerfilActivo.Username) ? App.PerfilActivo.Username : "Usuario");

            InicialPerfilActivo = NombrePerfilActivo.Substring(0, 1).ToUpper();
            AvatarUrlPerfilActivo = App.PerfilActivo.AvatarUrl ?? "";
            EsBetaTester = App.PerfilActivo.EsBetaTester;
        }

        private void CargarHistorialInicial()
        {
            _historyRepository.InicializarYCargar();

            foreach (var orden in _historyRepository.ObtenerCerradasDeHoy())
            {
                orden.TieneSeparadorAbiertas = false;
                orden.TieneSeparadorCategorias = false;

                if (!string.IsNullOrEmpty(orden.Id) && !_ordenesCerradasPorId.ContainsKey(orden.Id))
                {
                    OrdenesCerradas.Add(orden);
                    _ordenesCerradasPorId[orden.Id] = orden;
                }
            }

            if (OrdenesCerradas.Count > 0)
                IsExpCerradasExpanded = true;
        }

        public async Task<(bool exito, string rutaPdf, string mensaje)> ProcesarEtiquetaShopifyEnSegundoPlanoAsync(
            string orderId,
            Action<string> onProgreso = null)
        {
            if (string.IsNullOrWhiteSpace(orderId))
                return (false, null, "No hay ninguna orden seleccionada.");

            void NotificarPaso(string texto)
            {
                TxtEstadoCarga = texto;
                onProgreso?.Invoke(texto);
            }

            try
            {
                MostrarProgressBar = true;
                NotificarPaso($"Consultando orden #{orderId} en GIT...");

                string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
                string urlCheckout = $"{baseUrl}/modulos/sales_orders/so_check_out/so_check_out?sales_order={orderId}";
                string htmlCheckout = await _authService.GetHtmlPageAsync(urlCheckout);

                string shopifyId = EnviaService.ExtraerShopifyId(htmlCheckout);
                if (string.IsNullOrWhiteSpace(shopifyId))
                    return (false, null, "No se encontró 'Orden desde Shopify ID' en las Notas Internas de esta orden.");

                NotificarPaso($"Buscando pedido Shopify {shopifyId} en Envia.com...");
                var infoEnvia = await _enviaService.BuscarOrdenPorShopifyIdAsync(shopifyId);

                if (infoEnvia == null)
                    return (false, null, $"No se encontró la orden de Shopify {shopifyId} en Envia.com.");

                NotificarPaso(!infoEnvia.TieneEtiqueta
                    ? $"Creando envío y generando guía ({infoEnvia.OrderNumber})..."
                    : $"Descargando etiqueta existente ({infoEnvia.OrderNumber})...");

                string carpetaTemp = Path.Combine(Path.GetTempPath(), "GITPolyEtiquetas");
                var (rutaPdf, infoActualizada) = await _enviaService.ObtenerOGenerarEtiquetaPdfAsync(shopifyId, carpetaTemp);

                bool yaEstabaEnGit = DetallesActuales != null
                    && string.Equals(DetallesActuales.Id?.Trim(), orderId.Trim(), StringComparison.OrdinalIgnoreCase)
                    && DetallesActuales.Etiqueta?.TieneEtiqueta == true;

                if (!yaEstabaEnGit)
                {
                    NotificarPaso($"Adjuntando etiqueta {infoActualizada.TrackingNumber} en GIT...");
                    bool subidaOk = await _ordersService.SubirDocumentoOrdenAsync(orderId, rutaPdf, infoActualizada.TrackingNumber);

                    if (subidaOk && !string.IsNullOrWhiteSpace(infoActualizada.TrackingNumber))
                    {
                        string etiquetaFormateada = _labelService.FormatearNombreEtiqueta($"{infoActualizada.TrackingNumber}.pdf");
                        if (_ordenesAbiertasPorId.TryGetValue(orderId.Trim(), out var ordenLocal))
                        {
                            ordenLocal.Etiqueta = etiquetaFormateada;
                        }
                        if (DetallesActuales != null && string.Equals(DetallesActuales.Id?.Trim(), orderId.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            DetallesActuales.Etiqueta = await _labelService.CargarEtiquetaOrdenAsync(orderId.Trim());
                        }
                    }
                }

                NotificarPaso($"Imprimiendo etiqueta {infoActualizada.OrderNumber} ({infoActualizada.TrackingNumber})...");

                return (true, rutaPdf, $"Etiqueta {infoActualizada.OrderNumber} ({infoActualizada.TrackingNumber}) impresa correctamente.");
            }
            catch (Exception ex)
            {
                return (false, null, $"Error en Envia.com: {ex.Message}");
            }
            finally
            {
                MostrarProgressBar = false;
            }
        }

        public List<OrdenModel> BuscarEnHistorialSemanal(string criterio) => _historyRepository.Buscar(criterio);

        public void IniciarMonitoreoFlex() => _timerFlexEnVivo.Start();
        public void DetenerMonitoreoFlex() => _timerFlexEnVivo.Stop();

        private async void TimerFlexEnVivo_Tick(object sender, EventArgs e)
        {
            _timerFlexEnVivo.Stop();

            if (IdTiendaSeleccionada == "999" || IdTiendaSeleccionada == "998")
            {
                try
                {
                    List<OrderFlex> ordenesFlexPlanilla = await _ordersService.ObtenerOrdenesFlexAbiertasAsync(IdTiendaSeleccionada);
                    var idsNuevosHash = ordenesFlexPlanilla.Select(o => o.id).ToHashSet();

                    for (int i = OrdenesAbiertas.Count - 1; i >= 0; i--)
                    {
                        string idLocal = OrdenesAbiertas[i].Id;
                        if (!idsNuevosHash.Contains(idLocal))
                            CerrarOrdenLocal(idLocal);
                    }

                    foreach (OrderFlex orden in ordenesFlexPlanilla)
                    {
                        bool yaEstaCargada = _ordenesAbiertasPorId.ContainsKey(orden.id);
                        bool yaEstaCerradaHoy = _ordenesCerradasPorId.ContainsKey(orden.id);

                        if (!yaEstaCargada && !yaEstaCerradaHoy)
                        {
                            IsExpAbiertasExpanded = true;
                            var newOrder = new OrdenModel { Id = orden.id, Tienda = orden.tienda, Zona = orden.zona };
                            OrdenesAbiertas.Add(newOrder);
                            _ordenesAbiertasPorId[orden.id] = newOrder;
                            ColaIdsParaEnriquecer.Enqueue(orden.id);
                        }
                        else if (yaEstaCargada &&
                                 _ordenesAbiertasPorId.TryGetValue(orden.id, out var ordenExistente) &&
                                 ordenExistente.Tienda != orden.tienda &&
                                 orden.tienda == "Problema")
                        {
                            await _googleService.EscribirQREnPlanilla(IdTiendaSeleccionada, orden.id, orden.id);
                            CerrarOrdenLocal(orden.id);
                        }
                    }

                    OrderListHelper.ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                    _ = Tarea2_EnriquecerDatosEnFlujoAsync(_ctsEscaneoTienda?.Token ?? CancellationToken.None);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Timer Flex] Error en vivo: {ex.Message}");
                }
            }

            if (IdTiendaSeleccionada == "999" || IdTiendaSeleccionada == "998")
                _timerFlexEnVivo.Start();
        }

        public bool CerrarOrdenLocal(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden)) return false;

            try
            {
                DateTime ahora = DateTime.Now;
                OrdenModel ordenProcesada = null;

                if (_ordenesAbiertasPorId.TryGetValue(idOrden, out var ordenExistente))
                {
                    ordenProcesada = ordenExistente;
                    OrdenesAbiertas.Remove(ordenProcesada);
                    _ordenesAbiertasPorId.Remove(idOrden);
                    OrderListHelper.ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                }

                RemoverOrdenDeTodasLasCategorias(idOrden);

                if (_ordenesCerradasPorId.TryGetValue(idOrden, out var yaCerrada))
                {
                    if (ordenProcesada != null)
                    {
                        yaCerrada.Descripcion = ordenProcesada.Descripcion;
                        if (!string.IsNullOrWhiteSpace(ordenProcesada.Etiqueta))
                            yaCerrada.Etiqueta = ordenProcesada.Etiqueta;
                        yaCerrada.Tienda = ordenProcesada.Tienda;
                    }

                    _historyRepository.RegistrarOActualizarCierre(yaCerrada, ahora);

                    OrdenesCerradas.Remove(yaCerrada);
                    OrdenesCerradas.Insert(0, yaCerrada);
                    return true;
                }

                var ordenACerrar = ordenProcesada ?? new OrdenModel
                {
                    Id = idOrden,
                    Descripcion = "Orden Cerrada (Contingencia)",
                    Zona = "Contingencia"
                };

                _historyRepository.RegistrarOActualizarCierre(ordenACerrar, ahora);

                OrdenesCerradas.Insert(0, ordenACerrar);
                _ordenesCerradasPorId[ordenACerrar.Id] = ordenACerrar;
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ViewModel Error] Al cerrar orden local: {ex.Message}");
                return false;
            }
        }

        public bool RemoverOrdenDeTodasLasCategorias(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden)) return false;

            foreach (var grupo in CategoriasAgrupadas)
            {
                if (grupo?.Ordenes == null) continue;

                var item = grupo.Ordenes.FirstOrDefault(o => o.Id?.Trim().Equals(idOrden.Trim(), StringComparison.OrdinalIgnoreCase) == true);
                if (item != null)
                {
                    grupo.Ordenes.Remove(item);
                    OrderListHelper.ActualizarSeparadoresPorId(grupo.Ordenes, esParaCategorias: true);
                    return true;
                }
            }

            return false;
        }

        public Task<OrdenDetails> BuscarOrden(string idOrden, bool webViewInicializado)
            => _ordersService.ProcesarBusquedaDeOrdenAsync(idOrden, webViewInicializado);

        public async Task ClasificarYOrdenarTodoElBloqueAsync(List<OrdenModel> listaDeOrdenes)
        {
            var gruposNuevos = await Task.Run(() =>
                OrderListHelper.ConstruirGruposCategorias(listaDeOrdenes, _configService, _categoryClassifier));

            Application.Current.Dispatcher.Invoke(() =>
            {
                CategoriasAgrupadas.Clear();
                foreach (var g in gruposNuevos)
                    CategoriasAgrupadas.Add(g);

                CategoriasListas = true;
            });
        }

        public void ResetAllList()
        {
            CategoriasListas = false;
            MostrarVistaGeneral = true;

            OrdenesAbiertas.Clear();
            _ordenesAbiertasPorId.Clear();
            CategoriasAgrupadas.Clear();
        }

        public async void BuscarOrdenesPorTienda()
        {
            if (string.IsNullOrEmpty(IdTiendaSeleccionada)) return;

            _timerFlexEnVivo.Stop();
            _ctsEscaneoTienda?.Cancel();
            _ctsEscaneoTienda = new CancellationTokenSource();
            var token = _ctsEscaneoTienda.Token;

            if (IdTiendaSeleccionada == "999" || IdTiendaSeleccionada == "998")
            {
                ResetAllList();
                MostrarProgressBar = true;
                TxtEstadoCarga = "Conectando con Flex...";

                try
                {
                    List<OrderFlex> ordenesFlex = await _ordersService.ObtenerOrdenesFlexAbiertasAsync(IdTiendaSeleccionada);
                    var pendientes = ordenesFlex.Where(o => !_ordenesCerradasPorId.ContainsKey(o.id)).ToList();

                    if (pendientes.Count > 0)
                    {
                        IsExpAbiertasExpanded = true;
                        foreach (OrderFlex orden in pendientes)
                        {
                            var newOrder = new OrdenModel { Id = orden.id, Tienda = orden.tienda, Zona = orden.zona };
                            OrdenesAbiertas.Add(newOrder);
                            _ordenesAbiertasPorId[orden.id] = newOrder;
                            ColaIdsParaEnriquecer.Enqueue(orden.id);
                        }
                        OrderListHelper.ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                        MostrarProgressBar = false;
                        _ = Tarea2_EnriquecerDatosEnFlujoAsync(token);
                        _timerFlexEnVivo.Start();
                    }
                    else
                    {
                        TxtEstadoCarga = "Al dia con Flex!";
                        await Task.Delay(3000);
                        MostrarProgressBar = false;
                        _timerFlexEnVivo.Start();
                    }
                }
                catch (Exception ex)
                {
                    MostrarProgressBar = false;
                    MessageBox.Show($"Error al conectar con Google Sheets: {ex.Message}",
                                    "Error de Conexión", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
            else
            {
                _timerFlexEnVivo.Stop();
                ResetAllList();

                _ = Tarea1_DescargarYAgregarPaginasAsync(IdTiendaSeleccionada, token);
                _ = Tarea2_EnriquecerDatosEnFlujoAsync(token);
            }
        }

        private async Task Tarea1_DescargarYAgregarPaginasAsync(string tiendaId, CancellationToken cancellationToken)
        {
            MostrarProgressBar = true;
            TxtEstadoCarga = $"Conectando con {tiendaId}...";
            ColaIdsParaEnriquecer.Clear();
            OrdenesAbiertas.Clear();
            _ordersService.LimpiarCacheEnvia();
            _isScanningTask1Active = true;

            string urlFeeder = UrlModel.BuscarOrdenes;
            int paginaActual = 1;
            bool hayMasPaginas = true;

            try
            {
                while (hayMasPaginas && !cancellationToken.IsCancellationRequested)
                {
                    TxtEstadoCarga = $"Escaneando página {paginaActual}... ({OrdenesAbiertas.Count} órdenes válidas)";

                    var result = await _ordersService.ObtenerOrdenesOCASA(
                        IdTiendaSeleccionada,
                        paginaActual,
                        urlFeeder,
                        ColaIdsParaEnriquecer,
                        estado => TxtEstadoCarga = estado,
                        cancellationToken);

                    hayMasPaginas = result.HayMasPaginas;
                    if (result.HayMasPaginas) paginaActual++;

                    if (result.Ordenes != null && result.Ordenes.Count > 0)
                    {
                        var idsExistentes = new HashSet<string>(OrdenesAbiertas.Select(o => o.Id));

                        foreach (var ord in result.Ordenes)
                        {
                            if (!idsExistentes.Contains(ord.Id) && !_ordenesCerradasPorId.ContainsKey(ord.Id))
                            {
                                IsExpAbiertasExpanded = true;
                                OrdenesAbiertas.Add(ord);
                                _ordenesAbiertasPorId[ord.Id] = ord;
                                ColaIdsParaEnriquecer.Enqueue(ord.Id);
                            }
                        }

                        OrderListHelper.ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                    }

                    await Task.Delay(50, cancellationToken);
                }
            }
            catch (OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine("[TAREA 1] Escaneo cancelado por cambio de tienda.");
            }
            finally
            {
                MostrarProgressBar = false;
                _isScanningTask1Active = false;
            }
        }

        private async Task Tarea2_EnriquecerDatosEnFlujoAsync(CancellationToken cancellationToken)
        {
            try
            {
                while ((_isScanningTask1Active || !ColaIdsParaEnriquecer.IsEmpty) && !cancellationToken.IsCancellationRequested)
                {
                    if (ColaIdsParaEnriquecer.TryDequeue(out string id))
                    {
                        try
                        {
                            var datos = await _ordersService.EnriquecerOrden(id, cancellationToken);

                            if (_ordenesAbiertasPorId.TryGetValue(id, out var orden))
                            {
                                orden.Descripcion = datos.descripcion;
                                orden.Etiqueta = datos.etiqueta;
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"[TAREA 2 ERROR] Falló ID {id}: {ex.Message}");

                            if (_ordenesAbiertasPorId.TryGetValue(id, out var ordenFallida))
                            {
                                ordenFallida.Etiqueta = "Error";
                                ordenFallida.Descripcion = "Detalle no disponible";
                            }
                        }

                        await Task.Delay(150, cancellationToken);
                    }
                    else
                    {
                        await Task.Delay(200, cancellationToken);
                    }
                }

                if (cancellationToken.IsCancellationRequested) return;

                List<OrdenModel> copiaAbiertas;
                lock (OrdenesAbiertas)
                {
                    copiaAbiertas = OrdenesAbiertas.ToList();
                }

                await ClasificarYOrdenarTodoElBloqueAsync(copiaAbiertas);
            }
            catch (OperationCanceledException)
            {
                System.Diagnostics.Debug.WriteLine("[TAREA 2] Enriquecimiento cancelado por cambio de tienda.");
            }
        }

        public BuscarOrdenEnListaResult BuscarOrdenEnListas()
        {
            var result = new BuscarOrdenEnListaResult();
            string criterio = (_txtSearchOrderOnList ?? "").Trim();
            result.OrdenEncontrada.Id = "";

            if (string.IsNullOrEmpty(criterio))
                return result;

            bool Coincide(OrdenModel o) =>
                o != null && (
                    (!string.IsNullOrEmpty(o.Id) && o.Id.IndexOf(criterio, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(o.Etiqueta) && o.Etiqueta.IndexOf(criterio, StringComparison.OrdinalIgnoreCase) >= 0)
                );

            var abiertasCoincidentes = OrdenesAbiertas.Where(Coincide).ToList();
            var cerradasCoincidentes = OrdenesCerradas.Where(Coincide).ToList();

            result.CoincidenciasAbiertas = abiertasCoincidentes;
            result.CoincidenciasCerradas = cerradasCoincidentes;

            foreach (var ord in abiertasCoincidentes)
            {
                if (!result.TodasLasCoincidencias.Any(x => string.Equals(x.Id?.Trim(), ord.Id?.Trim(), StringComparison.OrdinalIgnoreCase)))
                    result.TodasLasCoincidencias.Add(ord);
            }

            foreach (var ord in cerradasCoincidentes)
            {
                if (!result.TodasLasCoincidencias.Any(x => string.Equals(x.Id?.Trim(), ord.Id?.Trim(), StringComparison.OrdinalIgnoreCase)))
                    result.TodasLasCoincidencias.Add(ord);
            }

            if (abiertasCoincidentes.Count > 0)
            {
                result.OrdenEncontrada = abiertasCoincidentes[0];
                result.EsAbierta = true;
                IsExpAbiertasExpanded = true;
            }
            else if (cerradasCoincidentes.Count > 0)
            {
                result.OrdenEncontrada = cerradasCoincidentes[0];
                result.EsAbierta = false;
                IsExpCerradasExpanded = true;
            }
            else
            {
                MessageBox.Show($"No se encontró ninguna orden (Abierta o Cerrada) que coincida con: '{criterio}'",
                                "Búsqueda sin resultados", MessageBoxButton.OK, MessageBoxImage.Information);
            }

            return result;
        }
    }

    public class BuscarOrdenEnListaResult
    {
        public OrdenModel OrdenEncontrada { get; set; } = new OrdenModel();
        public bool EsAbierta { get; set; }
        public List<OrdenModel> CoincidenciasAbiertas { get; set; } = new();
        public List<OrdenModel> CoincidenciasCerradas { get; set; } = new();
        public List<OrdenModel> TodasLasCoincidencias { get; set; } = new();
    }
}