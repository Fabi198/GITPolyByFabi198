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
        private static readonly string RutaArchivo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GITPolyByFabi198", "config.json");

        
        public ConfigurationModel CargarConfiguracion()
        {
            try
            {
                if (!File.Exists(RutaArchivo))
                    return new ConfigurationModel { UrlPlanilla = string.Empty, SpreadSheetId = string.Empty };

                string json = File.ReadAllText(RutaArchivo);

                return JsonSerializer.Deserialize<ConfigurationModel>(json) ?? new ConfigurationModel();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al cargar configuración: {ex.Message}");
                return new ConfigurationModel();
            }
        }

        
        public void GuardarConfiguracion(ConfigurationModel config)
        {
            try
            {
                string carpeta = Path.GetDirectoryName(RutaArchivo);
                if (!Directory.Exists(carpeta))
                    Directory.CreateDirectory(carpeta);

                string json = JsonSerializer.Serialize(config);

                File.WriteAllText(RutaArchivo, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al guardar configuración: {ex.Message}");
                throw new Exception("No se pudieron salvar los ajustes debido a un error interno del sistema.", ex);
            }
        }
    }
}
