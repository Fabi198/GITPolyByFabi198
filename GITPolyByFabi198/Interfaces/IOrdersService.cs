using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.OrderServices;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IOrdersService
    {
        void LimpiarCacheEnvia();
        Task<bool> SubirDocumentoOrdenAsync(string idOrden, string rutaPdfLocal, string trackingNumber);
        Task<OrdenDetails> ProcesarBusquedaDeOrdenAsync(string idOrden, bool webViewInicializado);
        Task<List<OrderFlex>> ObtenerOrdenesFlexAbiertasAsync(string idTienda);
        Task<OrdersPerPageResult> ObtenerOrdenesOCASA(
            string idTienda,
            int paginaActual,
            string urlFeeder,
            ConcurrentQueue<string> colaIdsCompartida,
            Action<string> onEstado = null,
            CancellationToken cancellationToken = default);
        Task<(string descripcion, string etiqueta)> EnriquecerOrden(
            string id,
            CancellationToken cancellationToken = default);
    }
}
