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
        private readonly AuthService _authService = new AuthService();
        private readonly QRService _qrService = new QRService();
        private readonly PrintService _printService = new PrintService();
        private readonly WebViewService _webviewService = new WebViewService();

        private string _idOrdenMain;
        private string _urlOrdenOriginal;


        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();

        public OrdenModel OrdenSeleccionada { get; set; }
        public ICommand ProcesarEtiquetaCommand { get; }






    }
}
