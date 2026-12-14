using GITPolyByFabi198.Services.OrderServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IWebViewService
    {
        FlujoWebView EstadoActual { get; set; }
        string UrlPendientePostLogin { get; set; }
        bool EvaluarCambioOrigen(string urlActual, string urlObjetivoAJAX, out string scriptAInyectar, string username = null, string password = null);
        NavigationResult EvaluarCargaCompleta(string urlActual, string idOrdenActual);
    }
}
