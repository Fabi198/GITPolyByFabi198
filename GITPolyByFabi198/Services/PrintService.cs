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

                // 2. Cargamos el documento usando el motor de Pdfium
                using (var documento = PdfDocument.Load(rutaPdf))
                {
                    // 3. Creamos el manejador de impresión nativo de Windows
                    using (var printDocument = documento.CreatePrintDocument())
                    {
                        // Configuramos destino y quitamos los diálogos de Windows
                        printDocument.PrinterSettings.PrinterName = nombreImpresora;
                        printDocument.PrintController = new StandardPrintController(); // Mutea el cartel de "Imprimiendo página X..."

                        // 🎯 AJUSTES Clave para térmicas/etiquetas:
                        // Forzamos a que el PDF se ajuste al tamaño físico de la etiqueta de la ticketera
                        printDocument.DefaultPageSettings.Margins = new Margins(0, 0, 0, 0);

                        // Lanzamos la orden directa a la cola de impresión de Windows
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
