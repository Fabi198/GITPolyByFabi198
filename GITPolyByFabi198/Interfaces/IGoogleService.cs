using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IGoogleService
    {
        Task<bool> EscribirQREnPlanilla(string idTienda, string idOrdenMain, string textoQr);
        Task<string> NombrePestana(string idTienda);
        Task<List<OrderFlex>> ObtenerOrdenesAbiertas(string idTienda);
    }
}
