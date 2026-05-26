using PdfiumViewer;
using System;
using System.Collections.Generic;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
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
