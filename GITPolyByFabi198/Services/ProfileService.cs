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
    public static class ProfileService
    {

        private static readonly string RutaArchivo = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "GITPolyByFabi198", "perfiles.json");

        public static List<ProfileModel> CargarPerfiles()
        {
            try
            {
                if (!File.Exists(RutaArchivo)) return new List<ProfileModel>();
                string json = File.ReadAllText(RutaArchivo);
                return JsonSerializer.Deserialize<List<ProfileModel>>(json) ?? new List<ProfileModel>();
            }
            catch { return new List<ProfileModel>(); }
        }

        public static void GuardarPerfiles(List<ProfileModel> perfiles)
        {
            try
            {
                string carpeta = Path.GetDirectoryName(RutaArchivo);
                if (!Directory.Exists(carpeta)) Directory.CreateDirectory(carpeta);

                string json = JsonSerializer.Serialize(perfiles);
                File.WriteAllText(RutaArchivo, json); // C# lo escribe y lo deja fijo en el disco
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex.Message); }
        }
    }
}
