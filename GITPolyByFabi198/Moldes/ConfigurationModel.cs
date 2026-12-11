using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Moldes
{
    public class ConfigurationModel
    {
        public string SpreadSheetId { get; set; } = string.Empty;
        public string UrlPlanilla { get; set; } = string.Empty;
        public string ImpresoraEtiquetas { get; set; } = string.Empty;
        public bool EsModoOscuro { get; set; } = false;

        // Credenciales y API Key de Envia.com (Shopify)
        public string EnviaUsuario { get; set; } = string.Empty;
        public string EnviaContrasena { get; set; } = string.Empty;
        public string EnviaToken { get; set; } = string.Empty;

        public string ExtraerIdDeUrl(string url)
        {
            try
            {
                int inicio = url.IndexOf("/d/") + 3;
                int fin = url.IndexOf("/", inicio);
                if (fin == -1) fin = url.Length;
                return url.Substring(inicio, fin - inicio);
            }
            catch
            {
                return url;
            }
        }
    }
}