using PdfiumViewer;
using System;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Windows;

namespace GITPolyByFabi198.Services
{
    public class PrintService
    {
        private readonly ConfigurationService _configService;

        public PrintService()
        {
            _configService = new ConfigurationService();
        }

        /// <summary>
        /// Devuelve true si la impresora configurada es térmica/Zebra (requiere recorte 10x15),
        /// o false si es una impresora común A4/Carta como HP, Epson, etc.
        /// </summary>
        public bool DebeRecortarEtiqueta()
        {
            var config = _configService.CargarConfiguracion();
            string nombreImpresora = config.ImpresoraEtiquetas;

            if (string.IsNullOrWhiteSpace(nombreImpresora))
                return false;

            // 1. Detección por nombre del driver
            string nombre = nombreImpresora.ToLower();
            string[] palabrasClaveTermicas =
            {
                "zebra",
                "zdesigner",
                "gk420",
                "gc420",
                "zd220",
                "zd230",
                "thermal",
                "termica",
                "térmica",
                "xprinter",
                "tsc",
                "godex"
            };

            if (palabrasClaveTermicas.Any(p => nombre.Contains(p)))
                return true;

            // 2. Respaldo por tamaño de papel configurado en Windows (<= 4.5 pulgadas = 450 centésimas)
            try
            {
                var settings = new PrinterSettings { PrinterName = nombreImpresora };
                if (settings.IsValid && settings.DefaultPageSettings.PaperSize.Width <= 450)
                {
                    return true;
                }
            }
            catch
            {
                // Si el driver no responde propiedades de papel, asumimos que no es térmica
            }

            return false;
        }

        public void ImprimirEtiquetaSilenciosa(string rutaPdf)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rutaPdf) || !File.Exists(rutaPdf))
                    throw new FileNotFoundException("El archivo PDF de la etiqueta no existe en la ruta especificada.");

                var config = _configService.CargarConfiguracion();
                string nombreImpresora = config.ImpresoraEtiquetas;

                if (string.IsNullOrEmpty(nombreImpresora))
                {
                    MessageBox.Show("No hay ninguna impresora configurada para etiquetas.\nPor favor, vaya a Configuración.",
                                    "Impresión cancelada", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                using (var documento = PdfDocument.Load(rutaPdf))
                {
                    using (var printDocument = documento.CreatePrintDocument())
                    {
                        printDocument.PrinterSettings.PrinterName = nombreImpresora;
                        printDocument.PrintController = new StandardPrintController();
                        printDocument.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

                        // Si NO es térmica (ej. HP A4), bajamos la resolución a 300 DPI o Draft
                        // para que PdfiumViewer no genere un bitmap gigante de 1200 DPI en memoria
                        if (!DebeRecortarEtiqueta())
                        {
                            var resolucionRapida = printDocument.PrinterSettings.PrinterResolutions
                                .Cast<PrinterResolution>()
                                .FirstOrDefault(r => r.Kind == PrinterResolutionKind.Draft || (r.X > 0 && r.X <= 300));

                            if (resolucionRapida != null)
                            {
                                printDocument.DefaultPageSettings.PrinterResolution = resolucionRapida;
                            }
                        }

                        printDocument.Print();
                    }
                }

                System.Diagnostics.Debug.WriteLine($"[PrintService] Archivo enviado con éxito a {nombreImpresora}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PrintService ERROR] Falló el spooler de impresión: {ex.Message}");
                MessageBox.Show($"Error físico al mandar a la impresora: {ex.Message}", "Fallo de Impresión", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}