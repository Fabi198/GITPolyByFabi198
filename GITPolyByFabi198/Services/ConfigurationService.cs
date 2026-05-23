using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class ConfigurationService
    {

        private readonly string _rutaArchivo;

        public ConfigurationService()
        {
            
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string carpetaApp = Path.Combine(appData, "GITPolyByFabi198");

            if (!Directory.Exists(carpetaApp))
                Directory.CreateDirectory(carpetaApp);

            _rutaArchivo = Path.Combine(carpetaApp, "config.json");
        }

        public ConfigurationModel CargarConfiguracion()
        {
            if (!File.Exists(_rutaArchivo))
            {
                return new ConfigurationModel();
            }

            try
            {
                string json = File.ReadAllText(_rutaArchivo);
                return JsonSerializer.Deserialize<ConfigurationModel>(json) ?? new ConfigurationModel();
            }
            catch
            {
                return new ConfigurationModel();
            }
        }

        public void GuardarConfiguracion(ConfigurationModel config)
        {
            try
            {
                // Extraemos automáticamente el ID de la planilla si el usuario pegó el Link completo
                if (!string.IsNullOrWhiteSpace(config.UrlPlanilla) && config.UrlPlanilla.Contains("/d/"))
                {
                    config.SpreadSheetId = config.ExtraerIdDeUrl(config.UrlPlanilla);
                }

                var opciones = new JsonSerializerOptions { WriteIndented = true };
                string json = JsonSerializer.Serialize(config, opciones);
                File.ReadAllText(_rutaArchivo);
                File.WriteAllText(_rutaArchivo, json);
            }
            catch (Exception ex)
            {
                throw new Exception($"No se pudieron salvar los ajustes: {ex.Message}");
            }
        }
    }
}
