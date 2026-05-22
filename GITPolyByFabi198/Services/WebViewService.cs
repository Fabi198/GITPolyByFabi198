using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class WebViewService
    {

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

    }

    public class NavigationResult
    {
        public bool EsCheckOut { get; set; }
        public string IdOrdenAIdCerrar { get; set; }
        public string ScriptParaInyectar { get; set; }
    }
}
