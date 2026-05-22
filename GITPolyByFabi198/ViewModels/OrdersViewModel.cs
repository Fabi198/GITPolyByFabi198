using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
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

        // 🌟 El Toolkit genera automáticamente la propiedad pública 'MostrarDetalles'
        [ObservableProperty]
        public bool _mostrarDetalles;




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

        private OrdenModel RemoverOrdenDeTodasLasCategorias(string idOrden)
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


    }
}
