using GITPolyByFabi198.Services.LabelServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface ILabelService
    {
        Task ImprimirPdfLocalAsync(string rutaPdf);
        Task<LabelResult> CargarEtiquetaOrdenAsync(string idOrden);
        Task<bool> DescargarEtiqueta(string urlDescarga, string nombreEtiMain, string idTienda, string nombrePestana, string idOrdenMain);
        string FormatearNombreEtiqueta(string namePdf);
        Task<string> ObtenerFechaDesdeUrlPdfAsync(string urlDescargaEtiqueta);
    }
}
