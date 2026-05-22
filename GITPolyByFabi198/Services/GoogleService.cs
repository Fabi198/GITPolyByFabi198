using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class GoogleService
    {

        private static readonly Lazy<GoogleService> _instance = new Lazy<GoogleService>(() => new GoogleService());
        public static GoogleService Instance => _instance.Value;

        private readonly string _jsonFilePath = "gitpolybyfabi198-a118ca377a08.json";
        private readonly string _applicationName = "GITPolyByFabi198";
        private string _spreadSheetId = "1selrkU2goUZMMNvQvptRGogtxlDzYDxESmhbaOUgboU";

        public SheetsService Service { get; private set; }

        private GoogleService()
        {
            InitializeGoogleSheetsService();
        }

        private void InitializeGoogleSheetsService()
        {
            try
            {
                GoogleCredential credential;

                
                using (var stream = new FileStream(_jsonFilePath, FileMode.Open, FileAccess.Read))
                {
                    credential = GoogleCredential.FromStream(stream)
                        .CreateScoped(
                            SheetsService.Scope.Spreadsheets,
                            SheetsService.Scope.Drive
                        );
                }

                
                Service = new SheetsService(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = credential,
                    ApplicationName = _applicationName
                });
            }
            catch (Exception ex)
            {
                throw new Exception($"Error fatal al inicializar Google Sheets: {ex.Message}", ex);
            }
        }



        public async Task<bool> EscribirQREnPlanilla(string nombrePestana, string idOrdenMain, string textoQr)
        {
            try
            {
                
                string rangoLectura = $"'{nombrePestana}'!C:C";

                
                var requestLectura = this.Service.Spreadsheets.Values.Get(_spreadSheetId, rangoLectura);
                var responseLectura = await requestLectura.ExecuteAsync();
                var filas = responseLectura.Values;

                int numeroFilaEncontrada = -1;

                
                for (int i = 0; i < filas.Count; i++)
                {
                    if (filas[i].Count > 0 && filas[i][0]?.ToString().Trim() == idOrdenMain.Trim())
                    {
                        
                        numeroFilaEncontrada = i + 1;
                        break;
                    }
                }

               
                if (numeroFilaEncontrada == -1)
                {
                    System.Diagnostics.Debug.WriteLine($"[Sheets] No se encontró el ID {idOrdenMain} en la columna C.");
                }

                
                string rangoEscritura = $"'{nombrePestana}'!D{numeroFilaEncontrada}";

                var listaValores = new List<IList<object>>
                                {
                                    new List<object> { textoQr } 
                                };

                ValueRange body = new ValueRange
                {
                    Values = listaValores
                };

                var requestEscritura = this.Service.Spreadsheets.Values.Update(body, _spreadSheetId, rangoEscritura);
                requestEscritura.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;

                await requestEscritura.ExecuteAsync();

                System.Diagnostics.Debug.WriteLine($"[Sheets] Columna D actualizada con éxito para la orden {idOrdenMain} en la fila {numeroFilaEncontrada}");

                return true;

            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al escribir QR en Sheets: {ex.Message}");

                return false;
            }
        }

    }
}
