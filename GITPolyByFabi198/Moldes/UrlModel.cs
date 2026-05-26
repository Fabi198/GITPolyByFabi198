using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Moldes
{
    public static class UrlModel
    {
        public static string BaseUrl = @"https://git.gestionresellers.com.ar";
        public static string BuscarOrden = @"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order=";
        public static string EtiquetaOrden = @"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order=";
        public static string UserAgent = @"Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36";
        public static string Login = @"https://git.gestionresellers.com.ar/login";
        public static string BuscarOrdenes = @"https://git.gestionresellers.com.ar/modulos/sales_orders/so_feeder";
        public static string DescargarEtiqueta = @"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/";
    }
}
