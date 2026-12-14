using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Services.ConfigServices;
using PdfiumViewer;
using System;
using System.Drawing.Printing;
using System.IO;
using System.Linq;

namespace GITPolyByFabi198.Services.LabelServices
{
    public class PrintService : IPrintService
    {
        private static readonly string[] PalabrasClaveTermicas =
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

        private readonly IConfigurationService _configService;

        public PrintService() : this(new ConfigurationService()) { }

        public PrintService(IConfigurationService configService)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        }

        public bool DebeRecortarEtiqueta()
        {
            var config = _configService.CargarConfiguracion();
            return EsImpresoraTermica(config?.ImpresoraEtiquetas);
        }

        private static bool EsImpresoraTermica(string nombreImpresora)
        {
            if (string.IsNullOrWhiteSpace(nombreImpresora))
                return false;

            string nombre = nombreImpresora.ToLowerInvariant();
            if (PalabrasClaveTermicas.Any(p => nombre.Contains(p)))
                return true;

            try
            {
                var settings = new PrinterSettings { PrinterName = nombreImpresora };
                if (settings.IsValid && settings.DefaultPageSettings.PaperSize.Width <= 450)
                    return true;
            }
            catch
            {
                // Si el driver no responde propiedades de papel, asumimos que no es térmica
            }

            return false;
        }

        public void ImprimirEtiquetaSilenciosa(string rutaPdf)
        {
            if (string.IsNullOrWhiteSpace(rutaPdf) || !File.Exists(rutaPdf))
                throw new FileNotFoundException("El archivo PDF de la etiqueta no existe en la ruta especificada.", rutaPdf);

            var config = _configService.CargarConfiguracion();
            string nombreImpresora = config?.ImpresoraEtiquetas;

            if (string.IsNullOrWhiteSpace(nombreImpresora))
                throw new InvalidOperationException("No hay ninguna impresora configurada para etiquetas. Por favor, vaya a Configuración.");

            bool esTermica = EsImpresoraTermica(nombreImpresora);

            try
            {
                using var documento = PdfDocument.Load(rutaPdf);
                using var printDocument = documento.CreatePrintDocument();

                printDocument.PrinterSettings.PrinterName = nombreImpresora;
                printDocument.PrintController = new StandardPrintController();
                printDocument.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

                if (!esTermica)
                {
                    var resolucionRapida = printDocument.PrinterSettings.PrinterResolutions
                        .Cast<PrinterResolution>()
                        .FirstOrDefault(r => r.Kind == PrinterResolutionKind.Draft || (r.X > 0 && r.X <= 300));

                    if (resolucionRapida != null)
                        printDocument.DefaultPageSettings.PrinterResolution = resolucionRapida;
                }

                printDocument.Print();
                System.Diagnostics.Debug.WriteLine($"[PrintService] Archivo enviado con éxito a {nombreImpresora}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[PrintService ERROR] Falló el spooler de impresión: {ex.Message}");
                throw new InvalidOperationException($"Error físico al mandar a la impresora '{nombreImpresora}': {ex.Message}", ex);
            }
        }
    }
}