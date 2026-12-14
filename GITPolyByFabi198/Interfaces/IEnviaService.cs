using GITPolyByFabi198.Services.EnviaServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IEnviaService
    {
        Task<HashSet<string>> ObtenerShopifyIdsCorreoArgentinoAsync(int maxPaginas = 5);
        Task<(string rutaPdf, EnviaOrdenInfo info)> ObtenerOGenerarEtiquetaPdfAsync(string shopifyId, string carpetaDestino);
        Task<EnviaOrdenInfo> BuscarOrdenPorShopifyIdAsync(string shopifyId);
    }
}
