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
        // 📁 Definimos la ruta fija hacia el archivo config.json en AppData
        private static readonly string RutaArchivo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GITPolyByFabi198", "config.json");

        /// <summary>
        /// Carga la configuración del disco. Si no existe, devuelve un modelo vacío listo para usar.
        /// </summary>
        public ConfigurationModel CargarConfiguracion()
        {
            try
            {
                // Si el archivo no existe, retornamos un modelo con valores por defecto vacíos
                if (!File.Exists(RutaArchivo))
                    return new ConfigurationModel { UrlPlanilla = string.Empty, SpreadSheetId = string.Empty };

                string json = File.ReadAllText(RutaArchivo);

                // Deserializamos usando System.Text.Json igual que con los perfiles
                return JsonSerializer.Deserialize<ConfigurationModel>(json) ?? new ConfigurationModel();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al cargar configuración: {ex.Message}");
                return new ConfigurationModel();
            }
        }

        /// <summary>
        /// Guarda la configuración en el disco asegurando la creación de la carpeta.
        /// </summary>
        public void GuardarConfiguracion(ConfigurationModel config)
        {
            try
            {
                // 🎯 LA SOLUCIÓN: Extraemos el directorio y nos aseguramos de que exista
                string carpeta = Path.GetDirectoryName(RutaArchivo);
                if (!Directory.Exists(carpeta))
                    Directory.CreateDirectory(carpeta);

                // Serializamos el objeto de configuración a JSON de manera limpia
                string json = JsonSerializer.Serialize(config);

                // Guardamos el archivo de forma segura en el disco
                File.WriteAllText(RutaArchivo, json);
            }
            catch (Exception ex)
            {
                // Dejamos registro en la consola de depuración por si ocurre un fallo físico de permisos
                System.Diagnostics.Debug.WriteLine($"Error al guardar configuración: {ex.Message}");
                throw new Exception("No se pudieron salvar los ajustes debido a un error interno del sistema.", ex);
            }
        }
    }
}
