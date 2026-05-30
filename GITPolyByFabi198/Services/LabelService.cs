using GITPolyByFabi198.Moldes;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using HtmlAgilityPack;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;

namespace GITPolyByFabi198.Services
{
    public class LabelService
    {

        private readonly AuthService _authService = AuthService.Instance;
        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly QRService _qrService = new QRService();
        private readonly PrintService _printService = new PrintService();

        public LabelService()
        {

        }




        public async Task<LabelResult> CargarEtiquetaOrdenAsync(string idOrden)
        {
            string urlFeeder = $"{UrlModel.EtiquetaOrden}{idOrden}";


            var formData = new Dictionary<string, string>
            {
                { "tg_paginate_documents_no", "1" },
                { "_", "" }
            };

            try
            {

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);


                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (root.TryGetProperty("documents", out JsonElement documents) && documents.GetArrayLength() > 0)
                    {
                        JsonElement primerDoc = documents[0];
                        string nombrePdf = primerDoc.GetProperty("name").GetString();
                        string downloadHtml = primerDoc.GetProperty("download").GetString();


                        HtmlDocument linkDoc = new HtmlDocument();
                        linkDoc.LoadHtml(downloadHtml);
                        var aTag = linkDoc.DocumentNode.SelectSingleNode("//a");

                        if (aTag != null)
                        {
                            string urlDescargaEtiqueta = UrlModel.DescargarEtiqueta + aTag.GetAttributeValue("href", "");
                            string contenidoBoton = "";

                            Match match = Regex.Match(nombrePdf, @"\d+");

                            if (match.Success)
                            {
                                contenidoBoton = match.Value;
                            }
                            else
                            {
                                contenidoBoton = System.IO.Path.GetFileNameWithoutExtension(nombrePdf);
                            }

                            return new LabelResult
                            {
                                TieneEtiqueta = true,
                                NumeroEtiqueta = contenidoBoton,
                                UrlDescarga = urlDescargaEtiqueta
                            };
                        }
                    }
                    else
                    {
                        return new LabelResult
                        {
                            TieneEtiqueta = false,
                            NumeroEtiqueta = null,
                            UrlDescarga = null
                        };
                    }
                }
            }
            catch
            {
                return new LabelResult
                {
                    TieneEtiqueta = false,
                    NumeroEtiqueta = null,
                    UrlDescarga = null
                };
            }

            return new LabelResult
            {
                TieneEtiqueta = false,
                NumeroEtiqueta = null,
                UrlDescarga = null
            };
        }
    
    
        public async Task<bool> DescargarEtiqueta(string urlDescarga, string nombreEtiMain, string idTienda, string nombrePestana, string idOrdenMain)
        {
            try
            {
                string carpetaDescargas = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                string rutaCompletaPdf = Path.Combine(carpetaDescargas, $"mercadoenvios_{nombreEtiMain}.pdf");
                string rutaPdfListoParaImprimir = "";

                bool descargaExitosa = await DescargarYGuardarPdfDesdeUrlAsync(urlDescarga, rutaCompletaPdf);

                if (descargaExitosa)
                {

                    if (idTienda == "999" || idTienda == "998")
                    {

                        string textoQr = await _qrService.ExtraerTextoDelQrDesdeArchivoFisico(rutaCompletaPdf);

                        if (!string.IsNullOrEmpty(textoQr))
                        {
                            
                            System.Diagnostics.Debug.WriteLine($"QR Extraído con éxito: {textoQr}");

                            _ = await _googleService.EscribirQREnPlanilla(idTienda, idOrdenMain, textoQr);
                            
                            return true;
                        }
                        else
                        {
                            rutaPdfListoParaImprimir = RecortarEtiquetaTermica(rutaCompletaPdf);
                            System.Diagnostics.Debug.WriteLine($"RutaPdfParaImprimirFLEX: {rutaPdfListoParaImprimir}");
                            if (rutaPdfListoParaImprimir != "")
                            {
                                _printService.ImprimirEtiquetaSilenciosa(rutaPdfListoParaImprimir);
                            }
                            MessageBox.Show("Se descargó el PDF pero no se pudo leer ningún QR adentro del mismo.");
                            System.Diagnostics.Debug.WriteLine("Se descargó el PDF pero no se pudo leer ningún QR adentro del mismo.");
                        }


                        return true;
                    }


                    rutaPdfListoParaImprimir = RecortarEtiquetaTermica(rutaCompletaPdf);
                    System.Diagnostics.Debug.WriteLine($"RutaPdfParaImprimir: {rutaPdfListoParaImprimir}");
                    if (rutaPdfListoParaImprimir != "")
                    {
                        _printService.ImprimirEtiquetaSilenciosa(rutaPdfListoParaImprimir);
                    }
                    return true;

                }
                else
                {
                    MessageBox.Show("No se pudo descargar la etiqueta. Revisá la conexión a internet.",
                                    "Error de Descarga", MessageBoxButton.OK, MessageBoxImage.Error);

                    return false;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al descargar la etiqueta: {ex.Message}");
                return false;
            }
        }

        private async Task<bool> DescargarYGuardarPdfDesdeUrlAsync(string urlDescargaEtiqueta, string rutaGuardado)
        {
            try
            {
                
                var client = _authService.GetHttpClient();
                byte[] pdfBytes = await client.GetByteArrayAsync(urlDescargaEtiqueta);
                await File.WriteAllBytesAsync(rutaGuardado, pdfBytes);

                
                await File.WriteAllBytesAsync(rutaGuardado, pdfBytes);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al descargar PDF con sesión: {ex.Message}");
                return false;
            }
        }

        private string RecortarEtiquetaTermica(string rutaPdfOriginal)
        {

            string rutaPdfRecortado = rutaPdfOriginal.Replace(".pdf", "_recortado.pdf");


            PdfSharp.Pdf.PdfDocument pdfDocument = PdfSharp.Pdf.IO.PdfReader.Open(rutaPdfOriginal, PdfDocumentOpenMode.Modify);

            PdfSharp.Pdf.PdfPage pagina = pdfDocument.Pages[0];


            XRect rect = new XRect(10, 0, 300, 600);
            PdfSharp.Pdf.PdfRectangle cropRect = new PdfSharp.Pdf.PdfRectangle(rect);



            pagina.CropBox = cropRect;
            pagina.MediaBox = cropRect;


            pdfDocument.Save(rutaPdfRecortado);


            System.Diagnostics.Debug.WriteLine($"[Crop Duro] PDF re-dimensionado a {108}x{220}mm: {rutaPdfRecortado}");
            return rutaPdfRecortado;
        }

        public string FormatearNombreEtiqueta(string namePdf)
        {
            if (string.IsNullOrEmpty(namePdf)) return "Sin Etiqueta";

            string nombreSinExt = System.IO.Path.GetFileNameWithoutExtension(namePdf).ToLower();

            
            if (nombreSinExt.StartsWith("mercadoenvio"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    return nombreSinExt.Substring(nombreSinExt.Length - 4);
                }
            }
            
            else if (nombreSinExt.StartsWith("e") || nombreSinExt.StartsWith("i"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    
                    return "E" + nombreSinExt.Substring(nombreSinExt.Length - 4);
                }
            }

            return namePdf;
        }
    }

    public class LabelResult
    {
        public bool TieneEtiqueta { get; set; }
        public string NumeroEtiqueta { get; set; }
        public string UrlDescarga { get; set; }
    }
}
