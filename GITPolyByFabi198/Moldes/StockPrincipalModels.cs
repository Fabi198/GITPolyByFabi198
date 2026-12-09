using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GITPolyByFabi198.Moldes
{
    public enum EstadoCirculoOrden
    {
        Amarillo,       // no_serials (nada preparado)
        Naranja,        // in_progress con el artículo 100% cargado
        MitadAmarilloNaranja, // in_progress con el artículo sin cargar o incompleto
        Gris            // all_pls_closed (cerrada / preparada)
    }

    public class OrdenConEstadoItem
    {
        public string OrdenId { get; set; }
        public EstadoCirculoOrden Estado { get; set; }
        public int CantidadCargada { get; set; }
        public int CantidadSinCargar { get; set; }
        public string TooltipEstado { get; set; }

        public bool EsMitad => Estado == EstadoCirculoOrden.MitadAmarilloNaranja;

        public string ColorSolidoHex => Estado switch
        {
            EstadoCirculoOrden.Amarillo => "#FACC15",
            EstadoCirculoOrden.Naranja => "#F97316",
            EstadoCirculoOrden.Gris => "#94A3B8",
            _ => "Transparent"
        };
    }

    public class ComprometidoClienteRow
    {
        public string Cliente { get; set; }
        public int Comprometido { get; set; }
        public ObservableCollection<OrdenConEstadoItem> Ordenes { get; set; } = new ObservableCollection<OrdenConEstadoItem>();
    }

    public class StockPrincipalResult
    {
        public string ArticuloId { get; set; }
        public string NombreArticulo { get; set; }

        // Fila "Principal"
        public int Fisico { get; set; }
        public int Comprometido { get; set; }
        public int Disponible { get; set; }
        public int OC { get; set; }
        public int Proyectado { get; set; }

        // Tabla de Comprometidos
        public List<ComprometidoClienteRow> FilasComprometidos { get; set; } = new List<ComprometidoClienteRow>();

        // Totales calculados inferiores
        public int FisicosSinOrden { get; set; }
        public int ComprometidosYEnOrdenes { get; set; }
    }
}