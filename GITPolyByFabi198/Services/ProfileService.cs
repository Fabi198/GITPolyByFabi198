using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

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

        public static string OptimizarYGuardarAvatar(string rutaOriginal, string username)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rutaOriginal) || !File.Exists(rutaOriginal))
                    return null;

                string carpetaAvatares = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "GestionResellersDeposito", "Avatares");

                if (!Directory.Exists(carpetaAvatares))
                    Directory.CreateDirectory(carpetaAvatares);

                string rutaDestinoLocal = Path.Combine(carpetaAvatares, $"perfil_{username.ToLower()}.png");

                BitmapImage imagenOriginal = new BitmapImage();
                imagenOriginal.BeginInit();
                imagenOriginal.UriSource = new Uri(rutaOriginal);
                imagenOriginal.CacheOption = BitmapCacheOption.OnLoad;
                imagenOriginal.EndInit();

                TransformedBitmap imagenAchicada = new TransformedBitmap();
                imagenAchicada.BeginInit();
                imagenAchicada.Source = imagenOriginal;

                double escalaX = 150.0 / imagenOriginal.PixelWidth;
                double escalaY = 150.0 / imagenOriginal.PixelHeight;
                imagenAchicada.Transform = new System.Windows.Media.ScaleTransform(escalaX, escalaY);
                imagenAchicada.EndInit();

                PngBitmapEncoder encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(imagenAchicada));

                using (FileStream fs = new FileStream(rutaDestinoLocal, FileMode.Create))
                {
                    encoder.Save(fs);
                }

                return rutaDestinoLocal;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error optimizando avatar: {ex.Message}");
                return null;
            }
        }
    }
}
