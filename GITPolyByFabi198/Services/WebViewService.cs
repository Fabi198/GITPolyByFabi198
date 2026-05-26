using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{

    public enum FlujoWebView
    {
        Inactivo,
        EsperandoLogin,
        ProcesandoDespachoAutomatico,
        OperacionManual
    }





    public class WebViewService
    {

        private static readonly Lazy<WebViewService> _instance = new(() => new WebViewService());
        public static WebViewService Instance => _instance.Value;


        public FlujoWebView EstadoActual { get; set; } = FlujoWebView.Inactivo;
        public string UrlPendientePostLogin { get; set; } = null;

        private WebViewService() { }


        public bool EvaluarCambioOrigen(string urlActual, string urlObjetivoAJAX, out string scriptAInyectar)
        {
            scriptAInyectar = null;

            if (urlActual.Contains("login") || urlActual.Contains("auth") || urlActual.Contains("sign_in"))
            {
                EstadoActual = FlujoWebView.EsperandoLogin;

                if (!string.IsNullOrEmpty(urlObjetivoAJAX) && urlObjetivoAJAX.Contains("so_feeder") == false)
                {
                    UrlPendientePostLogin = urlObjetivoAJAX;
                    System.Diagnostics.Debug.WriteLine($"[SERVICIOL] Login detectado. Guardando URL en la recámara: {UrlPendientePostLogin}");
                }

                if (App.PerfilActivo != null)
                {
                    scriptAInyectar = JSInjectionModel.scriptInyeccionCompleta(App.PerfilActivo.Username, App.PerfilActivo.Password);
                    return true;
                }
            }

            return false;
        }


        public NavigationResult EvaluarCargaCompleta(string urlActual, string idOrdenActual)
        {
            var resultado = new NavigationResult();

            if (EstadoActual == FlujoWebView.EsperandoLogin && !urlActual.Contains("login") && !urlActual.Contains("auth"))
            {
                if (!string.IsNullOrEmpty(UrlPendientePostLogin))
                {
                    System.Diagnostics.Debug.WriteLine($"[SERVICIO] ¡Login superado con éxito! Teletransportando a orden guardada: {UrlPendientePostLogin}");

                    resultado.UrlParaRedirigirForzado = UrlPendientePostLogin;
                    UrlPendientePostLogin = null;

                    EstadoActual = FlujoWebView.ProcesandoDespachoAutomatico;
                    return resultado;
                }
            }

            if (urlActual.Contains("/sales_orders/so_check_out/so_check_out"))
            {
                if (EstadoActual == FlujoWebView.ProcesandoDespachoAutomatico)
                {
                    System.Diagnostics.Debug.WriteLine("[SERVICIO] Redirección automática post-AJAX ignorada con éxito.");
                    EstadoActual = FlujoWebView.OperacionManual;
                    resultado.EsCheckOut = false;
                    resultado.ScriptParaInyectar = JSInjectionModel.scriptAutoSelection;
                    return resultado;
                }

                if (EstadoActual == FlujoWebView.Inactivo || EstadoActual == FlujoWebView.OperacionManual)
                {
                    if (!string.IsNullOrEmpty(idOrdenActual))
                    {
                        resultado.EsCheckOut = true;
                        resultado.IdOrdenAIdCerrar = idOrdenActual;
                        EstadoActual = FlujoWebView.Inactivo;
                        return resultado;
                    }
                }
            }

            resultado.ScriptParaInyectar = JSInjectionModel.scriptAutoSelection;
            return resultado;
        }
    }

    public class NavigationResult
    {
        public bool EsCheckOut { get; set; }
        public string IdOrdenAIdCerrar { get; set; }
        public string ScriptParaInyectar { get; set; }
        public string UrlParaRedirigirForzado { get; set; }
    }
}
