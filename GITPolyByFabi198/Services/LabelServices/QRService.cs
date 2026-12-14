using GITPolyByFabi198.Interfaces;
using PdfiumViewer;
using System;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using ZXing;
using ZXing.Common;
using ZXing.Windows.Compatibility;

namespace GITPolyByFabi198.Services.LabelServices
{
    public class QRService : IQRService
    {
        public Task<string> ExtraerTextoDelQrDesdeArchivoFisico(string rutaPdf)
        {
            if (string.IsNullOrWhiteSpace(rutaPdf) || !File.Exists(rutaPdf))
                return Task.FromResult<string>(null);

            return Task.Run(() =>
            {
                try
                {
                    using var documento = PdfDocument.Load(rutaPdf);
                    using var imagenPagina = documento.Render(0, 300, 300, PdfRenderFlags.CorrectFromDpi);
                    using var bitmap = new Bitmap(imagenPagina);

                    var lector = new BarcodeReader
                    {
                        AutoRotate = true,
                        Options = new DecodingOptions
                        {
                            PossibleFormats = new[] { BarcodeFormat.QR_CODE },
                            TryHarder = true
                        }
                    };

                    var resultado = lector.Decode(bitmap);
                    return resultado != null
                        ? ConvertirJsonAlFormatoPistola(resultado.Text)
                        : null;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[Error PdfBarcodeReader] Falló la lectura: {ex.Message}");
                    return null;
                }
            });
        }

        public string ConvertirJsonAlFormatoPistola(string jsonCrudo)
        {
            if (string.IsNullOrWhiteSpace(jsonCrudo))
                return jsonCrudo;

            try
            {
                using JsonDocument doc = JsonDocument.Parse(jsonCrudo);
                JsonElement root = doc.RootElement;

                string id = root.GetProperty("id").GetString() ?? "";
                string senderId = root.GetProperty("sender_id").GetRawText();
                string hashCode = root.GetProperty("hash_code").GetString() ?? "";
                string securityDigit = root.GetProperty("security_digit").GetString() ?? "";

                string resultadoDeformado = $"id[Ñ[{id}[,[sender?id[Ñ{senderId},[hash?code[Ñ[{hashCode}[,[security?digit[Ñ[{securityDigit}[[*";
                return resultadoDeformado.Replace("/", "¡").Replace("=", "¿");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[QRService] Error al deformar el JSON: {ex.Message}");
                return jsonCrudo;
            }
        }
    }
}