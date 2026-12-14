using GITPolyByFabi198.Interfaces;
using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GITPolyByFabi198.Services.ProfileServices
{
    public class AvatarProcessor : IAvatarProcessor
    {
        private static readonly string CarpetaAvatares = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GITPolyByFabi198", "Avatares");

        private const double TamanoAvatarPx = 150.0;

        public string OptimizarYGuardarAvatar(string rutaOriginal, string username)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rutaOriginal) || !File.Exists(rutaOriginal))
                    return null;

                if (!Directory.Exists(CarpetaAvatares))
                    Directory.CreateDirectory(CarpetaAvatares);

                string idUnico = Guid.NewGuid().ToString("N").Substring(0, 8);
                string userLimpio = string.IsNullOrWhiteSpace(username) ? "user" : username.Trim().ToLowerInvariant();
                string rutaDestinoLocal = Path.Combine(CarpetaAvatares, $"perfil_{userLimpio}_{idUnico}.png");

                BitmapFrame frameOriginal;
                using (var stream = new FileStream(rutaOriginal, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    var decoder = BitmapDecoder.Create(
                        stream,
                        BitmapCreateOptions.PreservePixelFormat,
                        BitmapCacheOption.OnLoad);
                    frameOriginal = decoder.Frames[0];
                }

                BitmapSource imagenEnderezada = EnderezarSegunExif(frameOriginal);

                double escalaX = TamanoAvatarPx / imagenEnderezada.PixelWidth;
                double escalaY = TamanoAvatarPx / imagenEnderezada.PixelHeight;

                var imagenAchicada = new TransformedBitmap(
                    imagenEnderezada,
                    new ScaleTransform(escalaX, escalaY));

                var encoder = new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(imagenAchicada));

                using (var fs = new FileStream(rutaDestinoLocal, FileMode.Create))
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

        public void EliminarAvatarSiExiste(string rutaAvatar)
        {
            if (string.IsNullOrWhiteSpace(rutaAvatar) || !File.Exists(rutaAvatar))
                return;

            try
            {
                File.Delete(rutaAvatar);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"No se pudo eliminar el avatar '{rutaAvatar}': {ex.Message}");
            }
        }

        private static BitmapSource EnderezarSegunExif(BitmapFrame frame)
        {
            int anguloRotacion = 0;
            try
            {
                if (frame.Metadata is BitmapMetadata metadata &&
                    metadata.ContainsQuery("System.Photo.Orientation"))
                {
                    object orientacionObj = metadata.GetQuery("System.Photo.Orientation");
                    if (orientacionObj != null)
                    {
                        ushort orientacion = Convert.ToUInt16(orientacionObj);
                        anguloRotacion = orientacion switch
                        {
                            6 => 90,
                            3 => 180,
                            8 => 270,
                            _ => 0
                        };
                    }
                }
            }
            catch
            {
                anguloRotacion = 0;
            }

            return anguloRotacion != 0
                ? new TransformedBitmap(frame, new RotateTransform(anguloRotacion))
                : frame;
        }
    }
}