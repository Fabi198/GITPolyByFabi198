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

                // 1. Leemos el frame con BitmapCacheOption.OnLoad para acceder a los metadatos EXIF
                BitmapFrame frameOriginal;
                using (FileStream stream = new FileStream(rutaOriginal, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    BitmapDecoder decoder = BitmapDecoder.Create(
                        stream,
                        BitmapCreateOptions.PreservePixelFormat,
                        BitmapCacheOption.OnLoad);
                    frameOriginal = decoder.Frames[0];
                }

                // 2. Detectamos si la foto tiene rotación EXIF (típico de fotos de celular)
                int anguloRotacion = 0;
                if (frameOriginal.Metadata is BitmapMetadata metadata &&
                    metadata.ContainsQuery("System.Photo.Orientation"))
                {
                    object orientacionObj = metadata.GetQuery("System.Photo.Orientation");
                    if (orientacionObj != null)
                    {
                        ushort orientacion = Convert.ToUInt16(orientacionObj);
                        anguloRotacion = orientacion switch
                        {
                            6 => 90,   // Girada 90° en sentido horario
                            3 => 180,  // Invertida 180°
                            8 => 270,  // Girada 90° en sentido antihorario
                            _ => 0
                        };
                    }
                }

                BitmapSource imagenEnderezada = frameOriginal;
                if (anguloRotacion != 0)
                {
                    imagenEnderezada = new TransformedBitmap(
                        frameOriginal,
                        new System.Windows.Media.RotateTransform(anguloRotacion));
                }

                // 3. Redimensionamos a 150x150 usando la imagen ya enderezada
                double escalaX = 150.0 / imagenEnderezada.PixelWidth;
                double escalaY = 150.0 / imagenEnderezada.PixelHeight;

                TransformedBitmap imagenAchicada = new TransformedBitmap(
                    imagenEnderezada,
                    new System.Windows.Media.ScaleTransform(escalaX, escalaY));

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
