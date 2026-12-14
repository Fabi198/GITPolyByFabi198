using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using System;

namespace GITPolyByFabi198.Services.OrderServices
{
    public enum FlujoWebView
    {
        Inactivo,
        EsperandoLogin,
        ProcesandoDespachoAutomatico,
        OperacionManual
    }

    public class WebViewService : IWebViewService
    {
        private static readonly Lazy<WebViewService> _instance = new(() => new WebViewService());
        public static WebViewService Instance => _instance.Value;

        public FlujoWebView EstadoActual { get; set; } = FlujoWebView.Inactivo;
        public string UrlPendientePostLogin { get; set; } = null;

        public WebViewService() { }

        public bool EvaluarCambioOrigen(
            string urlActual,
            string urlObjetivoAJAX,
            out string scriptAInyectar,
            string username = null,
            string password = null)
        {
            scriptAInyectar = null;

            if (string.IsNullOrWhiteSpace(urlActual))
                return false;

            if (urlActual.Contains("login", StringComparison.OrdinalIgnoreCase) ||
                urlActual.Contains("auth", StringComparison.OrdinalIgnoreCase) ||
                urlActual.Contains("sign_in", StringComparison.OrdinalIgnoreCase))
            {
                EstadoActual = FlujoWebView.EsperandoLogin;

                if (!string.IsNullOrEmpty(urlObjetivoAJAX) && !urlObjetivoAJAX.Contains("so_feeder", StringComparison.OrdinalIgnoreCase))
                {
                    UrlPendientePostLogin = urlObjetivoAJAX;
                    System.Diagnostics.Debug.WriteLine($"[SERVICIO] Login detectado. Guardando URL en la recámara: {UrlPendientePostLogin}");
                }

                string user = username ?? App.PerfilActivo?.Username;
                string pass = password ?? App.PerfilActivo?.Password;

                if (!string.IsNullOrWhiteSpace(user))
                {
                    scriptAInyectar = JSInjectionModel.scriptInyeccionCompleta(user, pass);
                    return true;
                }
            }

            return false;
        }

        public NavigationResult EvaluarCargaCompleta(string urlActual, string idOrdenActual)
        {
            var resultado = new NavigationResult();

            if (string.IsNullOrWhiteSpace(urlActual))
                return resultado;

            if (EstadoActual == FlujoWebView.EsperandoLogin &&
                !urlActual.Contains("login", StringComparison.OrdinalIgnoreCase) &&
                !urlActual.Contains("auth", StringComparison.OrdinalIgnoreCase))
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

            if (urlActual.Contains("/sales_orders/so_check_out/so_check_out", StringComparison.OrdinalIgnoreCase))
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