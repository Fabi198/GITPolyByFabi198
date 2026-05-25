using GITPolyByFabi198.Moldes;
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


        private readonly ConfigurationService _configService;
        private readonly string _jsonFilePath = "gitpolybyfabi198-a118ca377a08.json";
        private readonly string _applicationName = "GITPolyByFabi198";
        private string _spreadSheetId = "";

        public SheetsService Service { get; private set; }

        private GoogleService()
        {

            _configService = new ConfigurationService();
            var config = _configService.CargarConfiguracion();
            _spreadSheetId = config.SpreadSheetId;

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



        public async Task<bool> EscribirQREnPlanilla(string idTienda, string idOrdenMain, string textoQr)
        {
            try
            {
                string nombrePestana = await NombrePestana(idTienda);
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


        public async Task<string> NombrePestana(string idTienda)
        {
            string nombrePestana = "";
            

            var spreadsheetRequest = this.Service.Spreadsheets.Get(_spreadSheetId);
            var spreadsheetMetadata = await spreadsheetRequest.ExecuteAsync();
            var todasLasHojas = spreadsheetMetadata.Sheets;




            switch (idTienda)
            {
                case "999":
                    var hojaHoy = todasLasHojas.FirstOrDefault(s => s.Properties.Index == 5);

                    if (hojaHoy == null)
                    {
                        throw new Exception("Error de estructura: No se encontró la 6ta pestaña (Index 5) en la planilla de Google.");
                    }

                    System.Diagnostics.Debug.WriteLine($"[LOGIC] Mapeo Fijo HOY (Index 5) -> Pestaña encontrada: '{hojaHoy.Properties.Title}'");
                    return hojaHoy.Properties.Title;
                case "998":
                    var hojaSiguiente = todasLasHojas.FirstOrDefault(s => s.Properties.Index == 4);

                    if (hojaSiguiente == null)
                    {
                        throw new Exception("Error de estructura: No se encontró la 5ta pestaña (Index 4) en la planilla de Google.");
                    }

                    System.Diagnostics.Debug.WriteLine($"[LOGIC] Mapeo Fijo MAÑANA (Index 4) -> Pestaña encontrada: '{hojaSiguiente.Properties.Title}'");
                    return hojaSiguiente.Properties.Title;
                default:
                    throw new Exception("ID de tienda no reconocido para formato de pestaña.");
            }

            return nombrePestana;
        }


        public async Task<List<OrderFlex>> ObtenerOrdenesAbiertas(string idTienda)
        {
            List<OrderFlex> ordenesAbiertas = new List<OrderFlex>();

            string nombrePestana = await NombrePestana(idTienda);
            string rango = $"'{nombrePestana}'!C2:J";

            try
            {
                
                var request = this.Service.Spreadsheets.Values.Get(_spreadSheetId, rango);
                var response = await request.ExecuteAsync();
                IList<IList<object>> valores = response.Values;

                if (valores != null && valores.Count > 0)
                {
                    foreach (var fila in valores)
                    {
                        
                        if (fila.Count > 0 && fila[0] != null && !string.IsNullOrWhiteSpace(fila[0].ToString()))
                        {
                            string idOrden = fila[0].ToString().Trim();

                            bool columnaD_Vacia = (fila.Count < 2 || fila[1] == null || string.IsNullOrWhiteSpace(fila[1].ToString()));

                            if (columnaD_Vacia)
                            {
                                string repartidor = "";
                                string tienda = "";
                                if (fila.Count > 4 && fila[4] != null)
                                {
                                    tienda = fila[4].ToString().Trim();
                                    if (fila.Count > 7 && fila[7] != null)
                                    {
                                        repartidor = fila[7].ToString().Trim();
                                        if (repartidor == "Problema") { tienda = "Problema"; }
                                    }
                                }

                                
                                ordenesAbiertas.Add(new OrderFlex
                                {
                                    id = idOrden,
                                    tienda = tienda
                                });
                            }
                        }
                    }
                }
            }
            catch (Google.GoogleApiException ex)
            {
                
                System.Diagnostics.Debug.WriteLine($"[Google API Error]: {ex.Message}");

                string motivoReal = "";

                switch (ex.HttpStatusCode)
                {
                    case System.Net.HttpStatusCode.NotFound:
                        motivoReal = "ERROR 404: No se encontró el archivo de Sheets. Revisá que el 'spreadsheetId' sea el correcto.";
                        break;

                    case System.Net.HttpStatusCode.Forbidden:
                        motivoReal = "ERROR 403: Acceso Denegado. Asegurate de haber compartido la planilla con el mail largo de la cuenta de servicio como Editor.";
                        break;

                    case System.Net.HttpStatusCode.BadRequest:
                        // El 99% de las veces que la pestaña no existe, Google tira un 400 (Bad Request)
                        motivoReal = $"ERROR 400: Petición incorrecta. Es muy probable que la pestaña '{nombrePestana}' NO exista en el documento, o el rango 'C2:D' esté mal formateado.\nDetalle de Google: {ex.Error.Message}";
                        break;

                    default:
                        motivoReal = $"Error de Google (HTTP {ex.HttpStatusCode}): {ex.Error?.Message ?? ex.Message}";
                        break;
                }

                throw new Exception($"Fallo en la comunicación con Flex Sheets.\n\n{motivoReal}", ex);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[C# Internal Error]: {ex.Message}");
                throw new Exception($"Error interno en la aplicación al procesar los datos de Flex: {ex.Message}", ex);
            }

            return ordenesAbiertas;
        }

    }
}
