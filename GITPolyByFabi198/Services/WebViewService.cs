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

            // Si detectamos pantalla de Login/Auth...
            if (urlActual.Contains("login") || urlActual.Contains("auth") || urlActual.Contains("sign_in"))
            {
                EstadoActual = FlujoWebView.EsperandoLogin;

                // 🟢 RESPALDO: Si veníamos con intenciones de ir al AJAX, nos guardamos la URL antes de que se pierda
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

            // 🟢 NUEVO INTERCEPTOR: Si veníamos de loguearnos con éxito y GIT nos mandó a cualquier lado (Dashboard)...
            if (EstadoActual == FlujoWebView.EsperandoLogin && !urlActual.Contains("login") && !urlActual.Contains("auth"))
            {
                // ...pero tenemos una URL en la recámara esperándonos:
                if (!string.IsNullOrEmpty(UrlPendientePostLogin))
                {
                    System.Diagnostics.Debug.WriteLine($"[SERVICIO] ¡Login superado con éxito! Teletransportando a orden guardada: {UrlPendientePostLogin}");

                    resultado.UrlParaRedirigirForzado = UrlPendientePostLogin;
                    UrlPendientePostLogin = null; // Vaciamos la recámara

                    // Volvemos a setear el estado correspondiente al despacho automático ya que ahora sí va a impactar el AJAX
                    EstadoActual = FlujoWebView.ProcesandoDespachoAutomatico;
                    return resultado;
                }
            }

            // Si la URL es la ficha de salida...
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















        /*
        private static readonly Lazy<WebViewService> _instance = new Lazy<WebViewService>(() => new WebViewService());

        public static WebViewService Instance => _instance.Value;

        public bool OnSourceChanged(string urlActual, string urlOrdenOriginal)
        {
            var result = false;

            System.Diagnostics.Debug.WriteLine($"[RADAR URL] Cambio de dirección detectado a: {urlActual}");

            // Si la URL contiene la palabra login o auth, atacamos sin esperar a que termine de cargar
            if (urlActual.Contains("login") || urlActual.Contains("auth") || urlActual.Contains("sign_in"))
            {
                System.Diagnostics.Debug.WriteLine("[RADAR URL] ¡PANTALLA DE LOGIN DETECTADA POR URL!");

                if (App.PerfilActivo != null)
                {
                    System.Diagnostics.Debug.WriteLine($"[RADAR URL] Inyectando datos para: {App.PerfilActivo.Username}");

                    result = true;
                }
            }


            if (!urlActual.Contains("login") && !urlActual.Contains("auth") && urlOrdenOriginal != null)
            {
                // Verificamos que no estemos ya en la orden para evitar bucles
                if (urlActual != urlOrdenOriginal)
                {
                    System.Diagnostics.Debug.WriteLine($"[TELETRANSPORTE] ¡Login superado! Redirigiendo a la orden original: {urlOrdenOriginal}");

                }
            }

            return result;
        }



        public NavigationResult OnNavigationCompleted(string urlActual, string idOrdenMain)
        {
            var resultado = new NavigationResult();

            if (urlActual.Contains("/sales_orders/so_check_out/so_check_out"))
            {
                if (!string.IsNullOrEmpty(idOrdenMain))
                {
                    resultado.EsCheckOut = true;
                    resultado.IdOrdenAIdCerrar = idOrdenMain;
                }
                return resultado;
            }

            resultado.ScriptParaInyectar = JSInjectionModel.scriptAutoSelection;
            return resultado;



        }
        */

    }

    public class NavigationResult
    {
        public bool EsCheckOut { get; set; }
        public string IdOrdenAIdCerrar { get; set; }
        public string ScriptParaInyectar { get; set; }
        public string UrlParaRedirigirForzado { get; set; }
    }
}
