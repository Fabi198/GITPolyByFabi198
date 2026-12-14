using CommunityToolkit.Mvvm.ComponentModel;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace GITPolyByFabi198.ViewModels
{
    partial class OrdersViewModel : ObservableObject
    {
        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly AuthService _authService = AuthService.Instance;
        private readonly OrdersService _ordersService = new OrdersService();
        private readonly LabelService _labelService = new LabelService();
        private readonly EnviaService _enviaService = new EnviaService();
        private readonly DispatcherTimer _timerFlexEnVivo;

        // Carpeta y lista completa para retención semanal (7 días) de órdenes cerradas
        private readonly string _carpetaHistorial = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HistorialSemanal");
        private List<OrdenModel> _historialSemanalCompleto = new();

        private bool _isScanningTask1Active = false;
        private bool _procesandoBusquedaExterna = false;
        private CancellationTokenSource _ctsEscaneoTienda;

        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        private Dictionary<string, OrdenModel> _ordenesAbiertasPorId = new();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();
        private Dictionary<string, OrdenModel> _ordenesCerradasPorId = new();

        // Colección dinámica de categorías (se arma a partir de categorias_config.json + Miscelaneous)
        public ObservableCollection<CategoriaGrupo> CategoriasAgrupadas { get; set; } = new ObservableCollection<CategoriaGrupo>();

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

        public ConcurrentQueue<string> ColaIdsParaEnriquecer { get; } = new ConcurrentQueue<string>();

        public OrdersViewModel()
        {
            // 1. Purgamos registros mayores a 7 días, guardamos el JSON semanal y cargamos en UI solo los de hoy
            InicializarHistorialSemanal();

            _timerFlexEnVivo = new DispatcherTimer();
            _timerFlexEnVivo.Interval = TimeSpan.FromSeconds(15);
            _timerFlexEnVivo.Tick += TimerFlexEnVivo_Tick;

            if (App.PerfilActivo != null)
            {
                NombrePerfilActivo = !string.IsNullOrWhiteSpace(App.PerfilActivo.Nombre)
                    ? App.PerfilActivo.Nombre
                    : (!string.IsNullOrWhiteSpace(App.PerfilActivo.Username) ? App.PerfilActivo.Username : "Usuario");

                InicialPerfilActivo = NombrePerfilActivo.Substring(0, 1).ToUpper();
                AvatarUrlPerfilActivo = App.PerfilActivo.AvatarUrl ?? "";
                EsBetaTester = App.PerfilActivo.EsBetaTester;
            }
        }

        /// <summary>
        /// Ejecuta en segundo plano todo el ciclo de Envia.com para órdenes de Shopify (279)
        /// sin abrir el WebPreview, sube el PDF adjunto a GIT (si aún no estaba adjunto) y reporta cada paso del progreso.
        /// </summary>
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
                {
                    return (false, null, "No se encontró 'Orden desde Shopify ID' en las Notas Internas de esta orden.");
                }

                NotificarPaso($"Buscando pedido Shopify {shopifyId} en Envia.com...");
                var infoEnvia = await _enviaService.BuscarOrdenPorShopifyIdAsync(shopifyId);

                if (infoEnvia == null)
                {
                    return (false, null, $"No se encontró la orden de Shopify {shopifyId} en Envia.com.");
                }

                if (!infoEnvia.TieneEtiqueta)
                {
                    NotificarPaso($"Creando envío y generando guía ({infoEnvia.OrderNumber})...");
                }
                else
                {
                    NotificarPaso($"Descargando etiqueta existente ({infoEnvia.OrderNumber})...");
                }

                string carpetaTemp = Path.Combine(Path.GetTempPath(), "GITPolyEtiquetas");
                var (rutaPdf, infoActualizada) = await _enviaService.ObtenerOGenerarEtiquetaPdfAsync(shopifyId, carpetaTemp);

                bool yaEstabaEnGit = DetallesActuales != null
                    && string.Equals(DetallesActuales.Id?.Trim(), orderId.Trim(), StringComparison.OrdinalIgnoreCase)
                    && DetallesActuales.Etiqueta?.TieneEtiqueta == true;

                // Subimos automáticamente el PDF de la etiqueta como documento adjunto en GIT solo si aún no estaba adjunto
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

        private void ActualizarSeparadoresPorId(IList<OrdenModel> lista, bool esParaCategorias)
        {
            if (lista == null) return;

            for (int i = 0; i < lista.Count; i++)
            {
                bool mostrarLinea = i > 0 && !string.Equals(
                    lista[i].Id?.Trim(),
                    lista[i - 1].Id?.Trim(),
                    StringComparison.OrdinalIgnoreCase);

                if (esParaCategorias)
                    lista[i].TieneSeparadorCategorias = mostrarLinea;
                else
                    lista[i].TieneSeparadorAbiertas = mostrarLinea;
            }
        }

        private string ObtenerRutaArchivoSemanal()
        {
            return Path.Combine(_carpetaHistorial, "ordenes_cerradas_semanal.json");
        }

        private void InicializarHistorialSemanal()
        {
            try
            {
                if (!Directory.Exists(_carpetaHistorial))
                {
                    Directory.CreateDirectory(_carpetaHistorial);
                }

                string carpetaDiariaVieja = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HistorialDiario");
                string archivoSemanal = ObtenerRutaArchivoSemanal();

                var listaAcumulada = new List<OrdenModel>();
                DateTime limite7Dias = DateTime.Now.AddDays(-7);

                if (File.Exists(archivoSemanal))
                {
                    string json = File.ReadAllText(archivoSemanal);
                    var guardadas = JsonSerializer.Deserialize<List<OrdenModel>>(json);
                    if (guardadas != null) listaAcumulada.AddRange(guardadas);
                }

                // Migración única si quedó algún archivo del formato diario anterior
                if (Directory.Exists(carpetaDiariaVieja))
                {
                    foreach (string f in Directory.GetFiles(carpetaDiariaVieja, "ordenes_cerradas_*.json"))
                    {
                        try
                        {
                            var viejas = JsonSerializer.Deserialize<List<OrdenModel>>(File.ReadAllText(f));
                            if (viejas != null)
                            {
                                foreach (var v in viejas)
                                {
                                    v.FechaCierre ??= File.GetLastWriteTime(f);
                                    if (!listaAcumulada.Any(x => x.Id == v.Id))
                                        listaAcumulada.Add(v);
                                }
                            }
                            File.Delete(f);
                        }
                        catch { }
                    }
                }

                // Purgamos al iniciar la app cualquier orden mayor a 7 días
                _historialSemanalCompleto = listaAcumulada
                    .Where(o => (o.FechaCierre ?? DateTime.Now) >= limite7Dias)
                    .OrderByDescending(o => o.FechaCierre ?? DateTime.MinValue)
                    .ToList();

                GuardarHistorialSemanal();

                // En la lista visual de la app (OrdenesCerradas) mostramos SOLO las cerradas de HOY
                foreach (var orden in _historialSemanalCompleto.Where(o => (o.FechaCierre ?? DateTime.Now).Date == DateTime.Today))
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
                {
                    IsExpCerradasExpanded = true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Historial Error] Al inicializar historial semanal: {ex.Message}");
            }
        }

        private void GuardarHistorialSemanal()
        {
            try
            {
                if (!Directory.Exists(_carpetaHistorial))
                {
                    Directory.CreateDirectory(_carpetaHistorial);
                }

                string archivoSemanal = ObtenerRutaArchivoSemanal();
                var opciones = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(_historialSemanalCompleto, opciones);
                File.WriteAllText(archivoSemanal, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Historial Error] Al guardar órdenes cerradas: {ex.Message}");
            }
        }

        private static string AgregarMarcaHoraCierre(string descripcion, DateTime momentoCierre)
        {
            string descBase = string.IsNullOrWhiteSpace(descripcion) ? "Orden Cerrada" : descripcion.Trim();
            string sello = momentoCierre.ToString("HH:mm:ss dd/MM/yyyy");

            descBase = Regex.Replace(
                descBase,
                @"\s*\[\d{2}:\d{2}:\d{2}\s+\d{2}/\d{2}/\d{4}\]$",
                "").Trim();

            return $"{descBase} [{sello}]";
        }

        private void ActualizarEnHistorialSemanal(OrdenModel orden)
        {
            if (orden == null || string.IsNullOrWhiteSpace(orden.Id)) return;

            _historialSemanalCompleto.RemoveAll(o => string.Equals(o.Id?.Trim(), orden.Id.Trim(), StringComparison.OrdinalIgnoreCase));
            _historialSemanalCompleto.Insert(0, orden);
            GuardarHistorialSemanal();
        }

        public List<OrdenModel> BuscarEnHistorialSemanal(string criterio)
        {
            if (string.IsNullOrWhiteSpace(criterio))
                return new List<OrdenModel>();

            string q = criterio.Trim();

            return _historialSemanalCompleto
                .Where(o =>
                    (!string.IsNullOrEmpty(o.Id) && o.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(o.Etiqueta) && o.Etiqueta.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(o.Descripcion) && o.Descripcion.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();
        }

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
                        {
                            CerrarOrdenLocal(idLocal);
                        }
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
                        else if (yaEstaCargada)
                        {
                            if (_ordenesAbiertasPorId.TryGetValue(orden.id, out var ordenExistente) && ordenExistente.Tienda != orden.tienda)
                            {
                                if (orden.tienda == "Problema")
                                {
                                    await _googleService.EscribirQREnPlanilla(IdTiendaSeleccionada, orden.id, orden.id);
                                    CerrarOrdenLocal(orden.id);
                                }
                            }
                        }
                    }

                    ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                    _ = Tarea2_EnriquecerDatosEnFlujoAsync(_ctsEscaneoTienda?.Token ?? CancellationToken.None);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Timer Flex] Error en vivo: {ex.Message}");
                }
            }

            if (IdTiendaSeleccionada == "999" || IdTiendaSeleccionada == "998")
            {
                _timerFlexEnVivo.Start();
            }
        }

        public bool CerrarOrdenLocal(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden)) return false;

            try
            {
                DateTime ahora = DateTime.Now;
                OrdenModel ordenProcesada = null;

                // 1. Intentamos obtener la orden directamente del diccionario (RÁPIDO)
                if (_ordenesAbiertasPorId.TryGetValue(idOrden, out var ordenExistente))
                {
                    ordenProcesada = ordenExistente;

                    OrdenesAbiertas.Remove(ordenProcesada);
                    _ordenesAbiertasPorId.Remove(idOrden);
                    ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                }

                // 2. Limpiamos las listas de categorías dinámicas por ID
                RemoverOrdenDeTodasLasCategorias(idOrden);

                // Si ya estaba en cerradas hoy, actualizamos su hora/fecha y la movemos arriba de todo
                if (_ordenesCerradasPorId.TryGetValue(idOrden, out var yaCerrada))
                {
                    string descOrigen = ordenProcesada != null ? ordenProcesada.Descripcion : yaCerrada.Descripcion;
                    yaCerrada.Descripcion = AgregarMarcaHoraCierre(descOrigen, ahora);
                    yaCerrada.FechaCierre = ahora;

                    if (ordenProcesada != null)
                    {
                        if (!string.IsNullOrWhiteSpace(ordenProcesada.Etiqueta))
                            yaCerrada.Etiqueta = ordenProcesada.Etiqueta;
                        yaCerrada.Tienda = ordenProcesada.Tienda;
                    }

                    yaCerrada.TieneSeparadorAbiertas = false;
                    yaCerrada.TieneSeparadorCategorias = false;

                    OrdenesCerradas.Remove(yaCerrada);
                    OrdenesCerradas.Insert(0, yaCerrada);
                    ActualizarEnHistorialSemanal(yaCerrada);
                    return true;
                }

                // Al cerrar una orden nueva:
                if (ordenProcesada != null)
                {
                    ordenProcesada.Descripcion = AgregarMarcaHoraCierre(ordenProcesada.Descripcion, ahora);
                    ordenProcesada.FechaCierre = ahora;
                    ordenProcesada.TieneSeparadorAbiertas = false;
                    ordenProcesada.TieneSeparadorCategorias = false;

                    OrdenesCerradas.Insert(0, ordenProcesada);
                    _ordenesCerradasPorId[ordenProcesada.Id] = ordenProcesada;
                    ActualizarEnHistorialSemanal(ordenProcesada);
                    return true;
                }
                else
                {
                    var newOrder = new OrdenModel
                    {
                        Id = idOrden,
                        Descripcion = AgregarMarcaHoraCierre("Orden Cerrada (Contingencia)", ahora),
                        FechaCierre = ahora,
                        Zona = "Contingencia",
                        TieneSeparadorAbiertas = false,
                        TieneSeparadorCategorias = false
                    };
                    OrdenesCerradas.Insert(0, newOrder);
                    _ordenesCerradasPorId[newOrder.Id] = newOrder;
                    ActualizarEnHistorialSemanal(newOrder);
                    return true;
                }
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

            bool encontradaYEliminada = false;

            foreach (var grupo in CategoriasAgrupadas)
            {
                if (grupo?.Ordenes == null) continue;

                var item = grupo.Ordenes.FirstOrDefault(o => o.Id?.Trim().Equals(idOrden.Trim(), StringComparison.OrdinalIgnoreCase) == true);

                if (item != null)
                {
                    grupo.Ordenes.Remove(item);
                    ActualizarSeparadoresPorId(grupo.Ordenes, esParaCategorias: true);
                    encontradaYEliminada = true;
                    break;
                }
            }

            return encontradaYEliminada;
        }

        public async Task<OrdenDetails> BuscarOrden(string idOrden, bool _webViewInicializado)
        {
            return await _ordersService.ProcesarBusquedaDeOrdenAsync(idOrden, _webViewInicializado);
        }

        public async Task ClasificarYOrdenarTodoElBloqueAsync(List<OrdenModel> listaDeOrdenes)
        {
            await Task.Run(() =>
            {
                var configService = new ConfigurationService();
                var reglas = configService.CargarReglasCategorias()
                    .OrderBy(r => r.Prioridad)
                    .ToList();

                // Diccionario por Clave de regla + bucket para Miscelaneous
                var buckets = reglas.ToDictionary(r => r.Clave, _ => new List<OrdenModel>());
                var tempMiscelaneous = new List<OrdenModel>();

                foreach (var orden in listaDeOrdenes)
                {
                    string clave = configService.ClasificarDescripcion(orden.Descripcion, reglas);

                    if (buckets.TryGetValue(clave, out var listaDestino))
                        listaDestino.Add(orden);
                    else
                        tempMiscelaneous.Add(orden);
                }

                // Construimos los grupos respetando exactamente el orden y nombres configurados por el usuario
                var gruposNuevos = new List<CategoriaGrupo>();

                foreach (var regla in reglas)
                {
                    var ordenadas = buckets[regla.Clave]
                        .OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase)
                        .ThenBy(o => o.Id)
                        .ToList();

                    ActualizarSeparadoresPorId(ordenadas, esParaCategorias: true);

                    gruposNuevos.Add(new CategoriaGrupo
                    {
                        Clave = regla.Clave,
                        NombreMostrar = regla.NombreMostrar,
                        Ordenes = new ObservableCollection<OrdenModel>(ordenadas)
                    });
                }

                // Miscelaneous siempre queda al final para todo lo que no coincidió con ninguna regla
                var miscOrdenadas = tempMiscelaneous
                    .OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(o => o.Id)
                    .ToList();

                ActualizarSeparadoresPorId(miscOrdenadas, esParaCategorias: true);

                gruposNuevos.Add(new CategoriaGrupo
                {
                    Clave = "Miscelaneous",
                    NombreMostrar = "Miscelaneous",
                    Ordenes = new ObservableCollection<OrdenModel>(miscOrdenadas)
                });

                Application.Current.Dispatcher.Invoke(() =>
                {
                    CategoriasAgrupadas.Clear();
                    foreach (var g in gruposNuevos)
                    {
                        CategoriasAgrupadas.Add(g);
                    }
                    CategoriasListas = true;
                });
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
                TxtEstadoCarga = $"Conectando con Flex...";

                try
                {
                    List<OrderFlex> ordenesFlex = await _ordersService.ObtenerOrdenesFlexAbiertasAsync(IdTiendaSeleccionada);

                    // Filtramos las que ya cerramos hoy localmente para no duplicarlas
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
                        ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
                        MostrarProgressBar = false;
                        _ = Tarea2_EnriquecerDatosEnFlujoAsync(token);

                        _timerFlexEnVivo.Start();
                    }
                    else
                    {
                        TxtEstadoCarga = $"Al dia con Flex!";
                        await Task.Delay(3000);
                        MostrarProgressBar = false;
                        _timerFlexEnVivo.Start();
                    }
                }
                catch (Exception ex)
                {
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

                    if (result.HayMasPaginas) { paginaActual++; }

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

                        ActualizarSeparadoresPorId(OrdenesAbiertas, esParaCategorias: false);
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
        public List<OrdenModel> CoincidenciasAbiertas { get; set; } = new List<OrdenModel>();
        public List<OrdenModel> CoincidenciasCerradas { get; set; } = new List<OrdenModel>();
        public List<OrdenModel> TodasLasCoincidencias { get; set; } = new List<OrdenModel>();
    }
}