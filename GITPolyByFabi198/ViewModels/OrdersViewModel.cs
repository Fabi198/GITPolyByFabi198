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

namespace GITPolyByFabi198.ViewModels
{
    partial class OrdersViewModel : ObservableObject
    {

        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly AuthService _authService = AuthService.Instance;
        private readonly OrdersService _ordersService = new OrdersService();
        private readonly DispatcherTimer _timerFlexEnVivo;

        private string _idOrdenMain;
        private string _urlOrdenOriginal;
        private bool _isScanningTask1Active = false;
        private bool _procesandoBusquedaExterna = false;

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
                        
                        bool yaEstaCargada = OrdenesAbiertas.Any(o => o.Id == orden.id);
                        bool mantieneTienda = OrdenesAbiertas.Any(o => o.Tienda == orden.tienda);
                        

                        if (!yaEstaCargada)
                        {
                            IsExpAbiertasExpanded = true;
                            
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                OrdenesAbiertas.Add(new OrdenModel { Id = orden.id, Tienda = orden.tienda });
                            });

                            
                            ColaIdsParaEnriquecer.Enqueue(orden.id);
                            
                        } else
                        {
                            if (!mantieneTienda)
                            {
                                if (orden.tienda == "Problema")
                                {
                                    await _googleService.EscribirQREnPlanilla(IdTiendaSeleccionada, orden.id, orden.id);
                                    CerrarOrdenLocal(orden.id);
                                }
                            }
                        }
                    }

                    // Si se agregaron órdenes nuevas a la cola y Tarea2 no está corriendo, podrías reactivarla.
                    // (Esto depende de cómo controle tu Tarea2 el fin de la cola).

                    _ = Tarea2_EnriquecerDatosEnFlujoAsync();
                }
                catch (Exception ex)
                {
                    // En el timer no clavamos un MessageBox molesto porque interrumpiría al operario.
                    // Simplemente lo registramos en la consola de depuración.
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

                OrdenModel ordenProcesada = RemoverOrdenDeTodasLasCategorias(idOrden);


                if (ordenProcesada != null)
                {

                    OrdenesAbiertas.Remove(ordenProcesada);
                    OrdenesCerradas.Add(ordenProcesada);
                    return true;
                }
                else
                {

                    OrdenesCerradas.Add(new OrdenModel
                    {
                        Id = idOrden,
                        Descripcion = "Orden Cerrada (Contingencia)"
                    });
                    return true;
                }

                System.Diagnostics.Debug.WriteLine($"[ViewModel] Orden {idOrden} movida a Cerradas con éxito.");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ViewModel Error] Al cerrar orden local: {ex.Message}");
                return false;
            }

            return false;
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

        public void ResetAllList()
        {
            OrdenesAbiertas.Clear();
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

                try
                {
                    
                    List<OrderFlex> ordenesFlex = await _ordersService.ObtenerOrdenesFlexAbiertasAsync(IdTiendaSeleccionada);

                    if (ordenesFlex.Count > 0)
                    {
                        IsExpAbiertasExpanded = true;
                        foreach (OrderFlex orden in ordenesFlex)
                        {
                            
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                OrdenesAbiertas.Add(new OrdenModel { Id = orden.id, Tienda = orden.tienda });
                            });

                            System.Diagnostics.Debug.WriteLine($"[Flex Ma;ana] Orden: ID: {orden.id}, Tienda: {orden.tienda}");
                            ColaIdsParaEnriquecer.Enqueue(orden.id);
                        }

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

            string urlFeeder = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_feeder";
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
                    App.Current.Dispatcher.Invoke(() =>
                    {
                        foreach (var ord in result.Ordenes)
                        {
                            if (!OrdenesAbiertas.Any(o => o.Id == ord.Id))
                                IsExpAbiertasExpanded = true;
                                OrdenesAbiertas.Add(ord);
                                ColaIdsParaEnriquecer.Enqueue(ord.Id);
                        }
                    });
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

                        string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={id}";
                        string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                        HtmlDocument doc = new HtmlDocument();
                        doc.LoadHtml(htmlContent);

                        var nodosArticulos = doc.DocumentNode.SelectNodes("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]/td[2]");

                        string articuloScrapeado = "Sin descripción";

                        if (nodosArticulos != null && nodosArticulos.Count > 0)
                        {
                            
                            articuloScrapeado = System.Net.WebUtility.HtmlDecode(nodosArticulos[0].InnerText.Trim());

                            
                            bool tieneMother = false;
                            bool tieneGabinete = false;
                            bool tieneRam = false;
                            bool tieneSolido = false;
                            bool tieneMicro = false;

                            
                            if (nodosArticulos.Count >= 5)
                            {
                                foreach (var nodo in nodosArticulos)
                                {
                                    string nombreArticulo = System.Net.WebUtility.HtmlDecode(nodo.InnerText.Trim()).ToLower();

                                    if (nombreArticulo.Contains("mother") || nombreArticulo.Contains("placa madre")) tieneMother = true;
                                    else if (nombreArticulo.Contains("gabinete") || nombreArticulo.Contains("kit gabinete")) tieneGabinete = true;
                                    else if (nombreArticulo.Contains("memoria") || nombreArticulo.Contains("ram")) tieneRam = true;
                                    else if (nombreArticulo.Contains("ssd") || nombreArticulo.Contains("solido") || nombreArticulo.Contains("sólido")) tieneSolido = true;
                                    else if (nombreArticulo.Contains("intel") || nombreArticulo.Contains("amd") || nombreArticulo.Contains("microprocesador") || nombreArticulo.Contains("procesador")) tieneMicro = true;
                                }
                            }

                            
                            if (tieneMother && tieneGabinete && tieneRam && tieneSolido && tieneMicro)
                            {
                                articuloScrapeado = "PC";
                            }
                        }


                        string etiquetaScrapeada = "Sin Etiqueta";
                        string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={id}";
                        var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                        string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                        using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                        {
                            JsonElement root = jsonDoc.RootElement;
                            if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                            {
                                string namePdf = docs[0].GetProperty("name").GetString() ?? "";
                                etiquetaScrapeada = FormatearNombreEtiqueta(namePdf);
                            }
                        }

                        App.Current.Dispatcher.Invoke(() =>
                        {
                            var ordenAModificar = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                            if (ordenAModificar != null)
                            {
                                ordenAModificar.Descripcion = articuloScrapeado;
                                ordenAModificar.Etiqueta = etiquetaScrapeada;
                            }
                        });

                    }
                    catch (Exception ex)
                    {
                        System.Diagnostics.Debug.WriteLine($"[TAREA 2 ERROR] Falló ID {id}: {ex.Message}");
                        App.Current.Dispatcher.Invoke(() =>
                        {
                            var ordenFallida = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                            if (ordenFallida != null)
                            {
                                ordenFallida.Etiqueta = "Error";
                                ordenFallida.Descripcion = "Detalle no disponible";
                            }
                        });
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
            System.Diagnostics.Debug.WriteLine("Clasificación de categorías completada en segundo plano.");
        }

        private string FormatearNombreEtiqueta(string namePdf)
        {
            if (string.IsNullOrEmpty(namePdf)) return "Sin Etiqueta";

            string nombreSinExt = System.IO.Path.GetFileNameWithoutExtension(namePdf).ToLower(); // "mercadoenvio_47085152576"

            // Regla 1: Si empieza con "mercadoenvios" o "mercadoenvio"
            if (nombreSinExt.StartsWith("mercadoenvio"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    return nombreSinExt.Substring(nombreSinExt.Length - 4); // Últimos 4 dígitos
                }
            }
            // Regla 2: Si empieza con E o I
            else if (nombreSinExt.StartsWith("e") || nombreSinExt.StartsWith("i"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    // "E" + los últimos 4 dígitos
                    return "E" + nombreSinExt.Substring(nombreSinExt.Length - 4);
                }
            }

            return namePdf; // Contingencia: si no cumple ninguna regla, deja el nombre original
        }

        public BuscarOrdenEnListaResult BuscarOrdenEnListas()
        {

            BuscarOrdenEnListaResult result = new BuscarOrdenEnListaResult();

            string criterio = _txtSearchOrderOnList.Trim().ToUpper();

            
            bool esBusquedaPorEtiqueta = (criterio.Length == 4);
            result.OrdenEncontrada.Id = "";

            
            foreach (OrdenModel orden in OrdenesAbiertas)
            {
                if (esBusquedaPorEtiqueta)
                {
                    if (!string.IsNullOrEmpty(orden.Etiqueta) && orden.Etiqueta.EndsWith(criterio))
                    {
                        result.OrdenEncontrada = orden;
                        result.EsAbierta = true;
                        break;
                    }
                }
                else
                {
                    if (orden.Id.ToUpper().Contains(criterio))
                    {
                        result.OrdenEncontrada = orden;
                        result.EsAbierta = true;
                        break;
                    }
                }
            }

            
            if (result.OrdenEncontrada.Id == "")
            {
                foreach (OrdenModel orden in OrdenesCerradas)
                {
                    if (esBusquedaPorEtiqueta)
                    {
                        if (!string.IsNullOrEmpty(orden.Etiqueta) && orden.Etiqueta.EndsWith(criterio))
                        {
                            result.OrdenEncontrada = orden;
                            result.EsAbierta = false;
                            break;
                        }
                    }
                    else
                    {
                        if (orden.Id.ToUpper().Contains(criterio))
                        {
                            result.OrdenEncontrada = orden;
                            result.EsAbierta = false;
                            break;
                        }
                    }
                }
            }

            
            if (result.OrdenEncontrada.Id != "")
            {
                if (result.EsAbierta)
                {
                    IsExpAbiertasExpanded = true;     
                }
                else
                {
                    IsExpCerradasExpanded = true;      
                }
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
