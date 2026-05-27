using IronBarCode;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace GITPolyByFabi198.Services
{
    public class QRService
    {


        public QRService() { }


        public async Task<string> ExtraerTextoDelQrDesdeArchivoFisico(string rutaPdf)
        {

            try
            {
                
                var pdfDocument = BarcodeReader.ReadPdf(rutaPdf);

                if (pdfDocument == null) return null;

                
                foreach (var barcode in pdfDocument)
                {
                    
                    if (barcode.BarcodeType == BarcodeEncoding.QRCode)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Lector exitoso] Contenido del QR: {barcode.Text}");

                        
                        return ConvertirJsonAlFormatoPistola(barcode.Text);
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
