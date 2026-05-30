using PdfiumViewer;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using ZXing;
using ZXing.Windows.Compatibility;

namespace GITPolyByFabi198.Services
{
    public class QRService
    {


        public QRService() { }


        public async Task<string> ExtraerTextoDelQrDesdeArchivoFisico(string rutaPdf)
        {

            try
            {

                using (var documento = PdfDocument.Load(rutaPdf))
                {
                    using (var imagenPagina = documento.Render(0, 300, 300, PdfRenderFlags.CorrectFromDpi))
                    {
                        using (var bitmap = new Bitmap(imagenPagina))
                        {
                            var lector = new BarcodeReader
                            {
                                AutoRotate = true,
                                Options = new ZXing.Common.DecodingOptions
                                {
                                    PossibleFormats = new[] { BarcodeFormat.QR_CODE },
                                    TryHarder = true
                                }
                            };

                            var resultado = lector.Decode(bitmap);

                            return resultado != null ? ConvertirJsonAlFormatoPistola(resultado.Text) : "No se encontró ningún código QR.";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"[Error PdfBarcodeReader] Falló la lectura: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"[Error PdfBarcodeReader] Falló la lectura: {ex.Message}");
            }

            
            return null;
        }

        public string ConvertirJsonAlFormatoPistola(string jsonCrudoFromIron)
        {
            try
            {
                
                using (JsonDocument doc = JsonDocument.Parse(jsonCrudoFromIron))
                {
                    JsonElement root = doc.RootElement;

                    
                    string id = root.GetProperty("id").GetString();

                    
                    string senderId = root.GetProperty("sender_id").GetRawText();

                    string hashCode = root.GetProperty("hash_code").GetString();
                    string securityDigit = root.GetProperty("security_digit").GetString();

                    
                    string resultadoDeformado = $"id[Ñ[{id}[,[sender?id[Ñ{senderId},[hash?code[Ñ[{hashCode}[,[security?digit[Ñ[{securityDigit}[[*";

                    
                    resultadoDeformado = resultadoDeformado.Replace("/", "¡").Replace("=", "¿");

                    return resultadoDeformado;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al deformar el JSON: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"Error al deformar el JSON: {ex.Message}");
                return jsonCrudoFromIron;
            }
        }
    }
}
