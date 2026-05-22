using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace GITPolyByFabi198.ViewModels
{
    class OrdersViewModel: ObservableObject
    {

        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly AuthService _authService = AuthService.Instance;
        private readonly QRService _qrService = new QRService();
        private readonly PrintService _printService = new PrintService();
        private readonly WebViewService _webviewService = new WebViewService();
        private readonly OrdersService _ordersService = new OrdersService();

        private string _idOrdenMain;
        private string _urlOrdenOriginal;


        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();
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

        public OrdenModel OrdenSeleccionada { get; set; }
        public ICommand ProcesarEtiquetaCommand { get; }

        [ObservableProperty]
        public OrdenDetails _detallesActuales;

        [ObservableProperty]
        public bool _mostrarDetalles;

        [ObservableProperty]
        private string _idTiendaSeleccionada = "";
        private ConcurrentQueue<string> _colaIdsParaEnriquecer = new ConcurrentQueue<string>();




        public void CerrarOrdenLocal(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden)) return;

            try
            {

                OrdenModel ordenProcesada = RemoverOrdenDeTodasLasCategorias(idOrden);


                if (ordenProcesada != null)
                {

                    OrdenesAbiertas.Remove(ordenProcesada);
                    OrdenesCerradas.Add(ordenProcesada);
                }
                else
                {

                    OrdenesCerradas.Add(new OrdenModel
                    {
                        Id = idOrden,
                        Descripcion = "Orden Cerrada (Contingencia)"
                    });
                }

                System.Diagnostics.Debug.WriteLine($"[ViewModel] Orden {idOrden} movida a Cerradas con éxito.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ViewModel Error] Al cerrar orden local: {ex.Message}");
            }
        }

        public OrdenModel RemoverOrdenDeTodasLasCategorias(string idOrden)
        {

            var listasCategorias = new List<ObservableCollection<OrdenModel>> {
                CatMonitores, CatImpresoras, CatSolidos, CatMemorias,
                CatMousesTeclados, CatRigidos, CatSdsExternos, CatPcs,
                CatGabinetes, CatMicros, CatMiscelaneous
    };

            OrdenModel ordenEncontrada = null;


            foreach (var lista in listasCategorias)
            {
                
                if (lista == null) continue;

                var item = lista.FirstOrDefault(o => o.Id == idOrden);
                if (item != null)
                {
                    ordenEncontrada = item;
                    lista.Remove(item);
                    break;
                }
            }

            return ordenEncontrada;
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

                    if (desc.Contains("mouse") || desc.Contains("teclado") || desc.Contains("kit teclado") || desc.Contains("auricular") || desc.Contains("webcam"))
                        tempMousesTeclados.Add(orden);
                    else if (desc.Contains("impresora") || desc.Contains("multifuncion"))
                        tempImpresoras.Add(orden);
                    else if (desc.Contains("ssd") || desc.Contains("solido") || desc.Contains("sólido"))
                        tempSolidos.Add(orden);
                    else if (desc.Contains("ddr4") || desc.Contains("ram") || desc.Contains("ddr5"))
                        tempMemorias.Add(orden);
                    else if (desc.Contains("monitor") || desc.Contains("tv") || desc.Contains("pantalla") || desc.Contains("televisor"))
                        tempMonitores.Add(orden);
                    else if (desc.Contains("gabinete"))
                        tempGabinetes.Add(orden);
                    else if (desc.Contains("micro ") || desc.Contains("micro procesador") || desc.Contains("amd") || desc.Contains("intel"))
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

                
                App.Current.Dispatcher.Invoke(() =>
                {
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
            });
        }

        private void ActualizarColeccion(ObservableCollection<OrdenModel> destino, List<OrdenModel> origen)
        {
            destino.Clear();
            foreach (var item in origen)
            {
                destino.Add(item);
            }
        }
    
    
        public async void BuscarOrdenesPorTienda()
        {
            if (string.IsNullOrEmpty(_idTiendaSeleccionada)) return;

            _timerFlexEnVivo.Stop();

            if (_idTiendaSeleccionada == "999" || _idTiendaSeleccionada == "998")
            {

                OrdenesAbiertas.Clear();
                _colaIdsParaEnriquecer = new ConcurrentQueue<string>();

                try
                {
                    
                    List<string> idsFlex = await ObtenerOrdenesFlexAbiertasAsync(idTienda);

                    if (idsFlex.Count > 0)
                    {
                        foreach (string id in idsFlex)
                        {
                            // PASO A: Creamos el objeto visual en la lista de la interfaz 
                            // Usá el mismo modelo y propiedades que use tu Tarea1 tradicional
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                OrdenesAbiertas.Add(new OrdenModel { Id = id });
                            });

                            // PASO B: Lo metemos en la cola para que la Tarea 2 sepa que tiene que procesarlo
                            _colaIdsParaEnriquecer.Enqueue(id);
                        }

                        // 5. Disparamos la Tarea 2 de siempre para que empiece a rellenar los datos en caliente
                        _ = Tarea2_EnriquecerDatosEnFlujoAsync();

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

                
                OrdenesAbiertas.Clear();
                _colaIdsParaEnriquecer = new ConcurrentQueue<string>();

                _ = Tarea1_DescargarYAgregarPaginasAsync(idTienda);
                _ = Tarea2_EnriquecerDatosEnFlujoAsync();

            }
        }
    
    
    
    
    }
}
