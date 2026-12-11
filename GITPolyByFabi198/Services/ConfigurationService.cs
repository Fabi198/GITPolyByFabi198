using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GITPolyByFabi198.Services
{
    public class ConfigurationService
    {
        private static readonly string CarpetaApp = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GITPolyByFabi198");

        private static readonly string RutaArchivo = Path.Combine(CarpetaApp, "config.json");
        private static readonly string RutaCategorias = Path.Combine(CarpetaApp, "categorias_config.json");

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
                if (!Directory.Exists(CarpetaApp))
                    Directory.CreateDirectory(CarpetaApp);

                string json = JsonSerializer.Serialize(config);
                File.WriteAllText(RutaArchivo, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al guardar configuración: {ex.Message}");
                throw new Exception("No se pudieron salvar los ajustes debido a un error interno del sistema.", ex);
            }
        }

        public List<CategoriaRegla> CargarReglasCategorias()
        {
            try
            {
                if (!File.Exists(RutaCategorias))
                {
                    var defaults = ObtenerReglasPorDefecto();
                    GuardarReglasCategorias(defaults);
                    return defaults;
                }

                string json = File.ReadAllText(RutaCategorias);
                var reglas = JsonSerializer.Deserialize<List<CategoriaRegla>>(json);
                return (reglas != null && reglas.Count > 0) ? reglas : ObtenerReglasPorDefecto();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al cargar reglas de categorías: {ex.Message}");
                return ObtenerReglasPorDefecto();
            }
        }

        public void GuardarReglasCategorias(List<CategoriaRegla> reglas)
        {
            if (!Directory.Exists(CarpetaApp))
                Directory.CreateDirectory(CarpetaApp);

            var opciones = new JsonSerializerOptions { WriteIndented = true };
            string json = JsonSerializer.Serialize(reglas, opciones);
            File.WriteAllText(RutaCategorias, json);
        }

        public List<CategoriaRegla> ObtenerReglasPorDefecto()
        {
            return new List<CategoriaRegla>
            {
                new CategoriaRegla
                {
                    Clave = "PCs",
                    NombreMostrar = "PCs",
                    Prioridad = 1,
                    Incluir = new() { "pc" },
                    Excluir = new(),
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "SdsExternos",
                    NombreMostrar = "SDs, Pendrives y Externos",
                    Prioridad = 2,
                    Incluir = new() { "micro sd", "microsd", "sd", "sdhc", "sdxc", "tarjeta sd", "pendrive", "pen drive", "flash drive", "externo", "externa", "portatil" },
                    Excluir = new() { "monitor" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Solidos",
                    NombreMostrar = "Sólidos (SSD / NVMe)",
                    Prioridad = 3,
                    Incluir = new() { "ssd", "solido", "solidos", "nvme", "m.2" },
                    Excluir = new() { "carry", "adaptador" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Rigidos",
                    NombreMostrar = "Rígidos (HDD)",
                    Prioridad = 4,
                    Incluir = new() { "hdd", "rigido", "rigidos", "disco duro" },
                    Excluir = new(),
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Memorias",
                    NombreMostrar = "Memorias RAM",
                    Prioridad = 5,
                    Incluir = new() { "ddr3", "ddr4", "ddr5", "sodimm", "so-dimm", "memoria ram", "4gb", "8gb", "16gb", "32gb", "64gb" },
                    Excluir = new() { "ssd", "placa de video", "rtx", "gtx", "rx", "pendrive", "micro sd", "sd" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Monitores",
                    NombreMostrar = "TVs y Monitores",
                    Prioridad = 6,
                    Incluir = new() { "monitor", "monitores", "tv", "televisor", "televisores", "smart tv" },
                    Excluir = new() { "soporte", "brazo", "cable" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Impresoras",
                    NombreMostrar = "Impresoras y Plotters",
                    Prioridad = 7,
                    Incluir = new() { "impresora", "impresoras", "multifuncion", "escaner", "scanner", "ploter", "plotter" },
                    Excluir = new() { "toner", "cartucho", "tinta", "cable" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Gabinetes",
                    NombreMostrar = "Gabinetes",
                    Prioridad = 8,
                    Incluir = new() { "gabinete", "gabinetes" },
                    Excluir = new() { "cooler" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Fuentes",
                    NombreMostrar = "Fuentes",
                    Prioridad = 9,
                    Incluir = new() { "fuente", "fuentes", "psu" },
                    Excluir = new() { "impresora", "notebook", "cargador", "tira led" },
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "MothersPlacas",
                    NombreMostrar = "Mothers y Placas de Video",
                    Prioridad = 10,
                    Incluir = new() { "mother", "mothers", "motherboard", "placa madre", "placa de video", "placas de video", "gpu", "rtx", "gtx", "radeon", "geforce" },
                    Excluir = new(),
                    ExcepcionesExclusion = new()
                },
                new CategoriaRegla
                {
                    Clave = "Micros",
                    NombreMostrar = "Micros",
                    Prioridad = 11,
                    Incluir = new() { "microprocesador", "procesador", "ryzen", "core i3", "core i5", "core i7", "core i9", "celeron", "pentium", "athlon", "micro", "amd", "intel" },
                    Excluir = new() { "mother", "motherboard", "placa madre", "disipador", "watercooling", "placa de video", "gpu", "cooler" },
                    ExcepcionesExclusion = new() { "sin cooler" }
                },
                new CategoriaRegla
                {
                    Clave = "MousesTeclados",
                    NombreMostrar = "Periféricos",
                    Prioridad = 12,
                    Incluir = new() { "mouse", "mouses", "teclado", "teclados", "auricular", "auriculares", "headset", "webcam", "camara web", "camara", "joystick", "gamepad", "pad mouse", "mousepad" },
                    Excluir = new(),
                    ExcepcionesExclusion = new()
                }
            };
        }

        public string ClasificarDescripcion(string descripcionOriginal, List<CategoriaRegla> reglas)
        {
            if (string.IsNullOrWhiteSpace(descripcionOriginal))
                return "Miscelaneous";

            string descLimpia = Regex.Replace(descripcionOriginal, @"\s*\[\d{2}/\d{2}\]\s*$", "").Trim();
            string desc = NormalizarTexto(descLimpia);

            foreach (var regla in reglas.OrderBy(r => r.Prioridad))
            {
                bool coincideInclusion = regla.Incluir.Any(palabra =>
                {
                    string p = NormalizarTexto(palabra);
                    return !string.IsNullOrEmpty(p) && Regex.IsMatch(desc, $@"\b{Regex.Escape(p)}\b");
                });

                if (!coincideInclusion)
                    continue;

                bool tieneExclusion = regla.Excluir.Any(exc =>
                {
                    string e = NormalizarTexto(exc);
                    return !string.IsNullOrEmpty(e) && desc.Contains(e);
                });

                if (tieneExclusion)
                {
                    bool salvada = regla.ExcepcionesExclusion.Any(excep =>
                    {
                        string s = NormalizarTexto(excep);
                        return !string.IsNullOrEmpty(s) && desc.Contains(s);
                    });

                    if (!salvada)
                        continue;
                }

                return regla.Clave;
            }

            return "Miscelaneous";
        }

        private static string NormalizarTexto(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";
            string formD = texto.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            foreach (char c in formD)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
        }


    }
}