using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using System;
using System.Collections.Generic;
using System.IO;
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

        /// <summary>
        /// Imprime un PDF ya descargado localmente (como las etiquetas 10x15 de Envia.com).
        /// - Si la impresora configurada es térmica (DebeRecortarEtiqueta == true): imprime directo sin recortar (ya es 4x6).
        /// - Si la impresora es común/A4 (DebeRecortarEtiqueta == false): lo centra en una página A4 a escala real para que no salga gigante.
        /// </summary>
        public Task ImprimirPdfLocalAsync(string rutaPdf)
        {
            if (string.IsNullOrWhiteSpace(rutaPdf) || !File.Exists(rutaPdf))
                throw new FileNotFoundException("No se encontró el archivo PDF de la etiqueta para imprimir.", rutaPdf);

            string rutaFinal = _printService.DebeRecortarEtiqueta()
                ? rutaPdf
                : AdecuarEtiquetaParaHojaA4(rutaPdf);

            System.Diagnostics.Debug.WriteLine($"[Envia Print] Imprimiendo PDF local (Térmica={_printService.DebeRecortarEtiqueta()}): {rutaFinal}");
            _printService.ImprimirEtiquetaSilenciosa(rutaFinal);

            return Task.CompletedTask;
        }

        /// <summary>
        /// Coloca una etiqueta 10x15 (STOCK_4X6) dentro de una hoja A4 manteniendo sus dimensiones físicas reales (~10x15 cm)
        /// en la esquina superior izquierda, evitando que el driver de impresora A4 la escale gigante a toda la hoja.
        /// </summary>
        private string AdecuarEtiquetaParaHojaA4(string rutaPdfOriginal)
        {
            string rutaPdfA4 = Path.Combine(
                Path.GetDirectoryName(rutaPdfOriginal) ?? Path.GetTempPath(),
                Path.GetFileNameWithoutExtension(rutaPdfOriginal) + "_a4.pdf");

            using (var form = XPdfForm.FromFile(rutaPdfOriginal))
            using (var docA4 = new PdfDocument())
            {
                PdfPage pageA4 = docA4.AddPage();
                pageA4.Size = PdfSharp.PageSize.A4;

                using (XGraphics gfx = XGraphics.FromPdfPage(pageA4))
                {
                    // Tamaño real 10x15 cm en puntos PDF (1 cm ≈ 28.35 pt -> ~283 x 425 pt)
                    double anchoDestino = XUnit.FromCentimeter(10.0).Point;
                    double altoDestino = XUnit.FromCentimeter(15.0).Point;
                    double margen = XUnit.FromCentimeter(1.0).Point;

                    gfx.DrawImage(form, new XRect(margen, margen, anchoDestino, altoDestino));
                }

                docA4.Save(rutaPdfA4);
            }

            return rutaPdfA4;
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
                        }
                        else
                        {
                            MessageBox.Show("Se descargó el PDF pero no se pudo leer ningún QR adentro del mismo.");
                            System.Diagnostics.Debug.WriteLine("Se descargó el PDF pero no se pudo leer ningún QR adentro del mismo.");
                        }
                    }

                    // Solo recorta si la impresora configurada es Zebra / térmica; si es HP/A4 imprime el original
                    if (_printService.DebeRecortarEtiqueta())
                    {
                        rutaPdfListoParaImprimir = RecortarEtiquetaTermica(rutaCompletaPdf);
                    }
                    else
                    {
                        rutaPdfListoParaImprimir = rutaCompletaPdf;
                    }

                    System.Diagnostics.Debug.WriteLine($"RutaPdfParaImprimir (Tienda {idTienda}): {rutaPdfListoParaImprimir}");

                    if (!string.IsNullOrEmpty(rutaPdfListoParaImprimir))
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

            // El using libera el archivo inmediatamente al terminar, evitando que quede bloqueado en disco
            using (PdfSharp.Pdf.PdfDocument pdfDocument = PdfSharp.Pdf.IO.PdfReader.Open(rutaPdfOriginal, PdfDocumentOpenMode.Modify))
            {
                PdfSharp.Pdf.PdfPage pagina = pdfDocument.Pages[0];

                XRect rect = new XRect(10, 0, 300, 600);
                PdfSharp.Pdf.PdfRectangle cropRect = new PdfSharp.Pdf.PdfRectangle(rect);

                pagina.CropBox = cropRect;
                pagina.MediaBox = cropRect;

                pdfDocument.Save(rutaPdfRecortado);
            }

            System.Diagnostics.Debug.WriteLine($"[Crop Duro] PDF re-dimensionado a 108x220mm: {rutaPdfRecortado}");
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

        public async Task<string> ObtenerFechaDesdeUrlPdfAsync(string urlDescargaEtiqueta)
        {
            if (string.IsNullOrEmpty(urlDescargaEtiqueta)) return "";

            try
            {
                var client = _authService.GetHttpClient();
                byte[] pdfBytes = await client.GetByteArrayAsync(urlDescargaEtiqueta);

                using (var ms = new MemoryStream(pdfBytes))
                using (var doc = PdfReader.Open(ms, PdfDocumentOpenMode.ReadOnly))
                {
                    string textoPdf = ExtraerTextoDePaginaPdf(doc.Pages[0]);
                    return ParsearFechaDeEtiqueta(textoPdf);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Fecha Etiqueta] Error leyendo PDF: {ex.Message}");
                return "";
            }
        }

        private string ParsearFechaDeEtiqueta(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";

            string textoNorm = Regex.Replace(texto, @"\s+", " ");

            var meses = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "ENE", "01" }, { "FEB", "02" }, { "MAR", "03" }, { "ABR", "04" },
                { "MAY", "05" }, { "JUN", "06" }, { "JUL", "07" }, { "AGO", "08" },
                { "SEP", "09" }, { "SET", "09" }, { "OCT", "10" }, { "NOV", "11" }, { "DIC", "12" }
            };

            var matchDespacharTexto = Regex.Match(
                textoNorm,
                @"Despachar\s*:?\s*[^\d]{0,25}?(\d{1,2})\s*[/\-]\s*(ENE|FEB|MAR|ABR|MAY|JUN|JUL|AGO|SEP|SET|OCT|NOV|DIC)[A-Z]*\b",
                RegexOptions.IgnoreCase);

            if (matchDespacharTexto.Success)
            {
                string dia = matchDespacharTexto.Groups[1].Value.PadLeft(2, '0');
                string mesAbrev = matchDespacharTexto.Groups[2].Value.ToUpper();
                if (meses.TryGetValue(mesAbrev, out string mesNum))
                {
                    return $"{dia}/{mesNum}";
                }
            }

            var matchDespacharNum = Regex.Match(
                textoNorm,
                @"Despachar\s*:?\s*[^\d]{0,25}?(\d{1,2})\s*/\s*(\d{1,2})(?:/\d{2,4})?\b",
                RegexOptions.IgnoreCase);

            if (matchDespacharNum.Success)
            {
                string dia = matchDespacharNum.Groups[1].Value.PadLeft(2, '0');
                string mes = matchDespacharNum.Groups[2].Value.PadLeft(2, '0');
                return $"{dia}/{mes}";
            }

            var matchMesTexto = Regex.Match(
                textoNorm,
                @"\b(\d{1,2})\s*[/\-\s]\s*(ENE|FEB|MAR|ABR|MAY|JUN|JUL|AGO|SEP|SET|OCT|NOV|DIC)[A-Z]*\b",
                RegexOptions.IgnoreCase);

            if (matchMesTexto.Success)
            {
                string dia = matchMesTexto.Groups[1].Value.PadLeft(2, '0');
                string mesAbrev = matchMesTexto.Groups[2].Value.ToUpper();
                if (meses.TryGetValue(mesAbrev, out string mesNum))
                {
                    return $"{dia}/{mesNum}";
                }
            }

            var matchNumerico = Regex.Match(textoNorm, @"\b(\d{1,2})/(\d{1,2})(?:/\d{2,4})?\b");
            if (matchNumerico.Success)
            {
                string dia = matchNumerico.Groups[1].Value.PadLeft(2, '0');
                string mes = matchNumerico.Groups[2].Value.PadLeft(2, '0');
                return $"{dia}/{mes}";
            }

            return "";
        }

        private string ExtraerTextoDePaginaPdf(PdfSharp.Pdf.PdfPage page)
        {
            var sb = new System.Text.StringBuilder();
            var content = PdfSharp.Pdf.Content.ContentReader.ReadContent(page);

            void ExtraerObjetos(PdfSharp.Pdf.Content.Objects.CObject obj)
            {
                if (obj is PdfSharp.Pdf.Content.Objects.COperator op)
                {
                    if (op.OpCode.Name == PdfSharp.Pdf.Content.Objects.OpCodeName.Tj.ToString() ||
                        op.OpCode.Name == PdfSharp.Pdf.Content.Objects.OpCodeName.TJ.ToString())
                    {
                        foreach (var operand in op.Operands)
                        {
                            if (operand is PdfSharp.Pdf.Content.Objects.CString cStr)
                                sb.Append(cStr.Value);
                            else if (operand is PdfSharp.Pdf.Content.Objects.CArray cArr)
                            {
                                foreach (var item in cArr)
                                    if (item is PdfSharp.Pdf.Content.Objects.CString subStr)
                                        sb.Append(subStr.Value);
                            }
                        }
                        sb.Append(' ');
                    }
                }
                else if (obj is PdfSharp.Pdf.Content.Objects.CSequence seq)
                {
                    foreach (var item in seq)
                        ExtraerObjetos(item);
                }
            }

            ExtraerObjetos(content);
            return sb.ToString();
        }
    }

    public class LabelResult
    {
        public bool TieneEtiqueta { get; set; }
        public string NumeroEtiqueta { get; set; }
        public string UrlDescarga { get; set; }
    }
}