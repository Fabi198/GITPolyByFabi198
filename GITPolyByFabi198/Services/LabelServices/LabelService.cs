using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.GITServices;
using GITPolyByFabi198.Services.GoogleServices;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;

namespace GITPolyByFabi198.Services.LabelServices
{
    public class LabelService : ILabelService
    {
        private readonly IAuthService _authService;
        private readonly IGoogleService _googleService;
        private readonly IQRService _qrService;
        private readonly IPrintService _printService;

        public LabelService()
            : this(AuthService.Instance, GoogleService.Instance, new QRService(), new PrintService())
        {
        }

        public LabelService(
            IAuthService authService,
            IGoogleService googleService,
            IQRService qrService,
            IPrintService printService)
        {
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _googleService = googleService ?? throw new ArgumentNullException(nameof(googleService));
            _qrService = qrService ?? throw new ArgumentNullException(nameof(qrService));
            _printService = printService ?? throw new ArgumentNullException(nameof(printService));
        }

        public Task ImprimirPdfLocalAsync(string rutaPdf)
        {
            if (string.IsNullOrWhiteSpace(rutaPdf) || !File.Exists(rutaPdf))
                throw new FileNotFoundException("No se encontró el archivo PDF de la etiqueta para imprimir.", rutaPdf);

            string rutaFinal = _printService.DebeRecortarEtiqueta()
                ? rutaPdf
                : PdfLabelProcessor.AdecuarEtiquetaParaHojaA4(rutaPdf);

            System.Diagnostics.Debug.WriteLine($"[Envia Print] Imprimiendo PDF local (Térmica={_printService.DebeRecortarEtiqueta()}): {rutaFinal}");
            _printService.ImprimirEtiquetaSilenciosa(rutaFinal);

            return Task.CompletedTask;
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

                using JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse);
                JsonElement root = jsonDoc.RootElement;

                if (root.TryGetProperty("documents", out JsonElement documents) && documents.GetArrayLength() > 0)
                {
                    JsonElement primerDoc = documents[0];
                    string nombrePdf = primerDoc.GetProperty("name").GetString() ?? "";
                    string downloadHtml = primerDoc.GetProperty("download").GetString() ?? "";

                    var linkDoc = new HtmlDocument();
                    linkDoc.LoadHtml(downloadHtml);
                    var aTag = linkDoc.DocumentNode.SelectSingleNode("//a");

                    if (aTag != null)
                    {
                        string urlDescargaEtiqueta = UrlModel.DescargarEtiqueta + aTag.GetAttributeValue("href", "");
                        Match match = Regex.Match(nombrePdf, @"\d+");
                        string contenidoBoton = match.Success
                            ? match.Value
                            : Path.GetFileNameWithoutExtension(nombrePdf);

                        return new LabelResult
                        {
                            TieneEtiqueta = true,
                            NumeroEtiqueta = contenidoBoton,
                            UrlDescarga = urlDescargaEtiqueta
                        };
                    }
                }
            }
            catch
            {
                // Si falla la consulta o el parseo, devolvemos sin etiqueta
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

                bool descargaExitosa = await DescargarYGuardarPdfDesdeUrlAsync(urlDescarga, rutaCompletaPdf);

                if (!descargaExitosa)
                {
                    MessageBox.Show("No se pudo descargar la etiqueta. Revisá la conexión a internet.",
                                    "Error de Descarga", MessageBoxButton.OK, MessageBoxImage.Error);
                    return false;
                }

                if (idTienda == "999" || idTienda == "998")
                {
                    string textoQr = await _qrService.ExtraerTextoDelQrDesdeArchivoFisico(rutaCompletaPdf);

                    if (!string.IsNullOrEmpty(textoQr))
                    {
                        System.Diagnostics.Debug.WriteLine($"QR Extraído con éxito: {textoQr}");
                        await _googleService.EscribirQREnPlanilla(idTienda, idOrdenMain, textoQr);
                    }
                    else
                    {
                        MessageBox.Show("Se descargó el PDF pero no se pudo leer ningún QR adentro del mismo.");
                    }
                }

                string rutaPdfListoParaImprimir = _printService.DebeRecortarEtiqueta()
                    ? PdfLabelProcessor.RecortarEtiquetaTermica(rutaCompletaPdf)
                    : rutaCompletaPdf;

                if (!string.IsNullOrEmpty(rutaPdfListoParaImprimir))
                {
                    _printService.ImprimirEtiquetaSilenciosa(rutaPdfListoParaImprimir);
                }

                return true;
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

        public string FormatearNombreEtiqueta(string namePdf) => LabelParser.FormatearNombreEtiqueta(namePdf);

        public async Task<string> ObtenerFechaDesdeUrlPdfAsync(string urlDescargaEtiqueta)
        {
            if (string.IsNullOrEmpty(urlDescargaEtiqueta)) return "";

            try
            {
                var client = _authService.GetHttpClient();
                byte[] pdfBytes = await client.GetByteArrayAsync(urlDescargaEtiqueta);
                string textoPdf = PdfLabelProcessor.ExtraerTextoDeBytesPdf(pdfBytes);
                return LabelParser.ParsearFechaDeEtiqueta(textoPdf);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Fecha Etiqueta] Error leyendo PDF: {ex.Message}");
                return "";
            }
        }
    }

    public class LabelResult
    {
        public bool TieneEtiqueta { get; set; }
        public string NumeroEtiqueta { get; set; }
        public string UrlDescarga { get; set; }
    }
}