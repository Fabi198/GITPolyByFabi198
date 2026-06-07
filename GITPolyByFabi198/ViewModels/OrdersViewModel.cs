using CommunityToolkit.Mvvm.ComponentModel;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using HtmlAgilityPack;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace GITPolyByFabi198.ViewModels
{
    partial class OrdersViewModel : ObservableObject
    {

        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly AuthService _authService = AuthService.Instance;
        private readonly OrdersService _ordersService = new OrdersService();
        private readonly LabelService _labelService = new LabelService();
        private readonly DispatcherTimer _timerFlexEnVivo;

        private string _idOrdenMain;
        private string _urlOrdenOriginal;
        private bool _isScanningTask1Active = false;
        private bool _procesandoBusquedaExterna = false;

        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        private Dictionary<string, OrdenModel> _ordenesAbiertasPorId = new();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();
        private Dictionary<string, OrdenModel> _ordenesCerradasPorId = new();
        public ObservableCollection<OrdenModel> CatMonitores { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatImpresoras { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatSolidos { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMemorias { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMousesTeclados { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatRigidos { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatSdsExternos { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatPcs { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMiscelaneous { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatGabinetes { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMicros { get; set; } = new ObservableCollection<OrdenModel>();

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


        public ConcurrentQueue<string> ColaIdsParaEnriquecer { get; } = new ConcurrentQueue<string>();


        public OrdersViewModel()
        {

            _timerFlexEnVivo = new DispatcherTimer();
            _timerFlexEnVivo.Interval = TimeSpan.FromSeconds(15);
            _timerFlexEnVivo.Tick += TimerFlexEnVivo_Tick;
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

                        if (!yaEstaCargada)
                        {
                            IsExpAbiertasExpanded = true;
                            var newOrder = new OrdenModel { Id = orden.id, Tienda = orden.tienda };
                            OrdenesAbiertas.Add(newOrder);
                            _ordenesAbiertasPorId[orden.id] = newOrder;
                            ColaIdsParaEnriquecer.Enqueue(orden.id);
                            
                        } else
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

                    _ = Tarea2_EnriquecerDatosEnFlujoAsync();
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Timer Flex] Error en vivo: {ex.Message}");
                }
            }

            // Volvemos a encender el reloj para la próxima vuelta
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
                OrdenModel ordenProcesada = null;

                // 1. Intentamos obtener la orden directamente del diccionario (RÁPIDO)
                if (_ordenesAbiertasPorId.TryGetValue(idOrden, out var ordenExistente))
                {
                    ordenProcesada = ordenExistente;

                    // La removemos de las colecciones principales
                    OrdenesAbiertas.Remove(ordenProcesada);
                    _ordenesAbiertasPorId.Remove(idOrden);
                }

                // 2. Limpiamos las listas de categorías por ID
                bool seBorroDeCategorias = RemoverOrdenDeTodasLasCategorias(idOrden);

                // 3. Manejo del flujo según si encontramos la orden o entramos en contingencia
                if (ordenProcesada != null)
                {
                    // Si no estaba en el diccionario principal pero sí en las categorías, la orden sigue siendo válida
                    OrdenesCerradas.Add(ordenProcesada);
                    _ordenesCerradasPorId[ordenProcesada.Id] = ordenProcesada;
                    return true;
                }
                else
                {
                    // Caso de contingencia: No estaba en el diccionario abierto
                    System.Diagnostics.Debug.WriteLine($"[ViewModel Warning] Orden no encontrada en abiertos. Contingencia para IdOrden: {idOrden}");

                    var newOrder = new OrdenModel
                    {
                        Id = idOrden,
                        Descripcion = "Orden Cerrada (Contingencia)"
                    };
                    OrdenesCerradas.Add(newOrder);
                    _ordenesCerradasPorId[newOrder.Id] = newOrder;
                    return true;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ViewModel Error] Al cerrar orden local: {ex.Message}");
                return false;
            }

            return false;
        }

        public bool RemoverOrdenDeTodasLasCategorias(string idOrden)
        {

            if (string.IsNullOrEmpty(idOrden)) return false;

            var listasCategorias = new List<ObservableCollection<OrdenModel>> {
                 CatMonitores, CatImpresoras, CatSolidos, CatMemorias,
                CatMousesTeclados, CatRigidos, CatSdsExternos, CatPcs,
                CatGabinetes, CatMicros, CatMiscelaneous
            };

            bool encontradaYEliminada = false;

            foreach (var lista in listasCategorias)
            {
                if (lista == null) continue;

                // Buscamos ignorando mayúsculas/minúsculas y espacios fantasmas
                var item = lista.FirstOrDefault(o => o.Id?.Trim().Equals(idOrden.Trim(), StringComparison.OrdinalIgnoreCase) == true);

                if (item != null)
                {
                    lista.Remove(item);
                    encontradaYEliminada = true;
                    // Si estás 100% seguro de que una orden solo puede estar en UNA categoría, 
                    // podés dejar el 'break;' acá. Si no, quitalo para que limpie todo.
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
                
                var tempMonitores = new List<OrdenModel>();
                var tempImpresoras = new List<OrdenModel>();
                var tempSolidos = new List<OrdenModel>();
                var tempMemorias = new List<OrdenModel>();
                var tempMousesTeclados = new List<OrdenModel>();
                var tempRigidos = new List<OrdenModel>();
                var tempSdsExternos = new List<OrdenModel>();
                var tempPcs = new List<OrdenModel>();
                var tempMiscelaneous = new List<OrdenModel>();
                var tempGabinetes = new List<OrdenModel>();
                var tempMicros = new List<OrdenModel>();

                
                foreach (var orden in listaDeOrdenes)
                {
                    if (string.IsNullOrEmpty(orden.Descripcion))
                    {
                        tempMiscelaneous.Add(orden);
                        continue;
                    }

                    string desc = orden.Descripcion.ToLower();

                    if (desc.Contains("mouse") || desc.Contains("teclado") || desc.Contains("kit teclado") || desc.Contains("auricular") || desc.Contains("webcam") || desc.Contains("cámara"))
                        tempMousesTeclados.Add(orden);
                    else if (desc.Contains("impresora") || desc.Contains("multifuncion"))
                        tempImpresoras.Add(orden);
                    else if (desc.Contains("ssd") || desc.Contains("solido") || desc.Contains("sólido"))
                        tempSolidos.Add(orden);
                    else if ((desc.Contains("ddr4") || desc.Contains("ddr5")) && desc.Contains("memoria"))
                        tempMemorias.Add(orden);
                    else if (desc.Contains("monitor") || desc.Contains("tv") || desc.Contains("pantalla") || desc.Contains("televisor"))
                        tempMonitores.Add(orden);
                    else if (desc.Contains("gabinete"))
                        tempGabinetes.Add(orden);
                    else if (desc.Contains("micro ") || desc.Contains("micro procesador") || desc.Contains("amd") || desc.Contains("intel") || desc.Contains("micro procesador"))
                        tempMicros.Add(orden);
                    else if (desc.Contains("disco rigido") || desc.Contains("hdd") || desc.Contains("rígido"))
                        tempRigidos.Add(orden);
                    else if (desc.Contains("sd") || desc.Contains("micro sd") || desc.Contains("externo") || desc.Contains("pendrive"))
                        tempSdsExternos.Add(orden);
                    else if (desc.Contains("pc"))
                        tempPcs.Add(orden);
                    else
                        tempMiscelaneous.Add(orden);
                }

                
                var ordMonitores = tempMonitores.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordImpresoras = tempImpresoras.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordSolidos = tempSolidos.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMemorias = tempMemorias.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMousesTeclados = tempMousesTeclados.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordRigidos = tempRigidos.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordSdsExternos = tempSdsExternos.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordPcs = tempPcs.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMiscelaneous = tempMiscelaneous.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordGabinetes = tempGabinetes.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMicros = tempMicros.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();

                ActualizarColeccion(CatMonitores, ordMonitores);
                ActualizarColeccion(CatImpresoras, ordImpresoras);
                ActualizarColeccion(CatSolidos, ordSolidos);
                ActualizarColeccion(CatMemorias, ordMemorias);
                ActualizarColeccion(CatMousesTeclados, ordMousesTeclados);
                ActualizarColeccion(CatRigidos, ordRigidos);
                ActualizarColeccion(CatSdsExternos, ordSdsExternos);
                ActualizarColeccion(CatPcs, ordPcs);
                ActualizarColeccion(CatMiscelaneous, ordMiscelaneous);
                ActualizarColeccion(CatGabinetes, ordGabinetes);
                ActualizarColeccion(CatMicros, ordMicros);
                
            });
        }

        private void ActualizarColeccion(ObservableCollection<OrdenModel> destino, List<OrdenModel> origen)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                destino.Clear();

                foreach (var item in origen)
                {
                    destino.Add(item);
                }
            });
        }

        public void ResetAllList()
        {
            OrdenesAbiertas.Clear();
            _ordenesAbiertasPorId.Clear();
            CatMonitores.Clear();
            CatImpresoras.Clear();
            CatSolidos.Clear();
            CatMemorias.Clear();
            CatMousesTeclados.Clear();
            CatRigidos.Clear();
            CatSdsExternos.Clear();
            CatPcs.Clear();
            CatMiscelaneous.Clear();
            CatGabinetes.Clear();
            CatMicros.Clear();
        }
    
        public async void BuscarOrdenesPorTienda()
        {
            if (string.IsNullOrEmpty(IdTiendaSeleccionada)) return;

            _timerFlexEnVivo.Stop();

            if (IdTiendaSeleccionada == "999" || IdTiendaSeleccionada == "998")
            {

                ResetAllList();
                MostrarProgressBar = true;
                TxtEstadoCarga = $"Conectando con Flex...";

                try
                {
                    
                    List<OrderFlex> ordenesFlex = await _ordersService.ObtenerOrdenesFlexAbiertasAsync(IdTiendaSeleccionada);

                    if (ordenesFlex.Count > 0)
                    {
                        IsExpAbiertasExpanded = true;
                        foreach (OrderFlex orden in ordenesFlex)
                        {
                            var newOrder = new OrdenModel { Id = orden.id, Tienda = orden.tienda };
                            OrdenesAbiertas.Add(newOrder);
                            _ordenesAbiertasPorId[orden.id] = newOrder;
                            System.Diagnostics.Debug.WriteLine($"[Flex Ma;ana] Orden: ID: {orden.id}, Tienda: {orden.tienda}");
                            ColaIdsParaEnriquecer.Enqueue(orden.id);
                        }
                        MostrarProgressBar = false;
                        _ = Tarea2_EnriquecerDatosEnFlujoAsync();

                        _timerFlexEnVivo.Start();
                    } else
                    {
                        TxtEstadoCarga = $"Al dia con Flex!";
                        await Task.Delay(3000);
                        MostrarProgressBar = false;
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

                _ = Tarea1_DescargarYAgregarPaginasAsync(IdTiendaSeleccionada);
                _ = Tarea2_EnriquecerDatosEnFlujoAsync();

            }
        }

        private async Task Tarea1_DescargarYAgregarPaginasAsync(string tiendaId)
        {

            MostrarProgressBar = true;
            TxtEstadoCarga = $"Conectando con {tiendaId}...";
            ColaIdsParaEnriquecer.Clear();
            OrdenesAbiertas.Clear();
            _isScanningTask1Active = true;

            string urlFeeder = UrlModel.BuscarOrdenes;
            int paginaActual = 1;
            bool hayMasPaginas = true;


            while (hayMasPaginas)
            {
                TxtEstadoCarga = $"Escaneando página {paginaActual}... ({OrdenesAbiertas.Count} órdenes válidas)";

                var result = await _ordersService.ObtenerOrdenesOCASA(IdTiendaSeleccionada, paginaActual, urlFeeder, ColaIdsParaEnriquecer);
                hayMasPaginas = result.HayMasPaginas;

                if (result.HayMasPaginas) { paginaActual++; }

                if (result.Ordenes != null && result.Ordenes.Count > 0)
                {

                    var idsExistentes = new HashSet<string>(OrdenesAbiertas.Select(o => o.Id));

                    foreach (var ord in result.Ordenes)
                    {

                        if(!idsExistentes.Contains(ord.Id))
                        {
                            IsExpAbiertasExpanded = true;
                            OrdenesAbiertas.Add(ord);
                            _ordenesAbiertasPorId[ord.Id] = ord;
                            ColaIdsParaEnriquecer.Enqueue(ord.Id);
                        }
                            
                    }
                }

                await Task.Delay(50);
            }

            MostrarProgressBar = false;
            _isScanningTask1Active = false;
        }

        private async Task Tarea2_EnriquecerDatosEnFlujoAsync()
        {

            while (_isScanningTask1Active || !ColaIdsParaEnriquecer.IsEmpty)
            {

                if (ColaIdsParaEnriquecer.TryDequeue(out string id))
                {
                    try
                    {

                        var datos = await _ordersService.EnriquecerOrden(id);


                        if (_ordenesAbiertasPorId.TryGetValue(id, out var orden))
                        {
                            orden.Descripcion = datos.descripcion;
                            orden.Etiqueta = datos.etiqueta;
                        }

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


                    await Task.Delay(150);
                }
                else
                {

                    await Task.Delay(200);
                }
            }

            List<OrdenModel> copiaAbiertas;
            lock (OrdenesAbiertas)
            {
                copiaAbiertas = OrdenesAbiertas.ToList();
            }

            await ClasificarYOrdenarTodoElBloqueAsync(copiaAbiertas);
        }

        public BuscarOrdenEnListaResult BuscarOrdenEnListas()
        {

            BuscarOrdenEnListaResult result = new BuscarOrdenEnListaResult();
            string criterio = _txtSearchOrderOnList.Trim().ToUpper();
            bool esBusquedaPorEtiqueta = (criterio.Length == 4);
            result.OrdenEncontrada.Id = "";

            if (!esBusquedaPorEtiqueta)
            {
                if (_ordenesAbiertasPorId.TryGetValue(criterio, out var ordenAbierta))
                {
                    result.OrdenEncontrada = ordenAbierta;
                    result.EsAbierta = true;
                }
                else if (_ordenesCerradasPorId.TryGetValue(criterio, out var ordenCerrada))
                {
                    result.OrdenEncontrada = ordenCerrada;
                    result.EsAbierta = false;
                }
            }
            else
            {
                foreach (OrdenModel orden in OrdenesAbiertas)
                {
                    if (!string.IsNullOrEmpty(orden.Etiqueta) && orden.Etiqueta.EndsWith(criterio))
                    {
                        result.OrdenEncontrada = orden;
                        result.EsAbierta = true;
                        break;
                    }
                }

                if (string.IsNullOrEmpty(result.OrdenEncontrada.Id))
                {
                    foreach (OrdenModel orden in OrdenesCerradas)
                    {
                        if (!string.IsNullOrEmpty(orden.Etiqueta) && orden.Etiqueta.EndsWith(criterio))
                        {
                            result.OrdenEncontrada = orden;
                            result.EsAbierta = false;
                            break;
                        }
                    }
                }
            }


            if (!string.IsNullOrEmpty(result.OrdenEncontrada.Id))
            {
                if (result.EsAbierta) IsExpAbiertasExpanded = true;
                else IsExpCerradasExpanded = true;
            }
            else
            {
                string tipoFiltro = esBusquedaPorEtiqueta ? "últimos 4 dígitos de etiqueta" : "ID de orden";
                MessageBox.Show($"No se encontró ninguna orden (Abierta o Cerrada) que coincida con el {tipoFiltro}: '{criterio}'",
                                "Búsqueda sin resultados", MessageBoxButton.OK, MessageBoxImage.Information);
            }


            return result;
        }

    }

    public class BuscarOrdenEnListaResult
    {
        public OrdenModel OrdenEncontrada { get; set; } = new OrdenModel();
        public bool EsAbierta { get; set; }
    }
}
