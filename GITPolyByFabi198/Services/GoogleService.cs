using GITPolyByFabi198.Moldes;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

                // Leemos ambas columnas de Pedido en una sola llamada (C y N)
                var batchRequest = this.Service.Spreadsheets.Values.BatchGet(_spreadSheetId);
                batchRequest.Ranges = new List<string>
                {
                    $"'{nombrePestana}'!C:C",
                    $"'{nombrePestana}'!N:N"
                };

                var batchResponse = await batchRequest.ExecuteAsync();
                var filasBloque1 = batchResponse.ValueRanges[0].Values; // Columna C (Automáticos)
                var filasBloque2 = batchResponse.ValueRanges[1].Values; // Columna N (Manual)

                string celdaDestino = null;

                // 1. Buscar en Columna C -> escribe en D
                int fila1 = BuscarFilaPorId(filasBloque1, idOrdenMain);
                if (fila1 != -1)
                {
                    celdaDestino = $"'{nombrePestana}'!D{fila1}";
                }
                else
                {
                    // 2. Buscar en Columna N -> escribe en O
                    int fila2 = BuscarFilaPorId(filasBloque2, idOrdenMain);
                    if (fila2 != -1)
                    {
                        celdaDestino = $"'{nombrePestana}'!O{fila2}";
                    }
                }

                if (string.IsNullOrEmpty(celdaDestino))
                {
                    System.Diagnostics.Debug.WriteLine($"[Sheets] No se encontró el ID {idOrdenMain} ni en la columna C ni en la columna N.");
                    return false;
                }

                var listaValores = new List<IList<object>>
                {
                    new List<object> { textoQr }
                };

                ValueRange body = new ValueRange
                {
                    Values = listaValores
                };

                var requestEscritura = this.Service.Spreadsheets.Values.Update(body, _spreadSheetId, celdaDestino);
                requestEscritura.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;

                await requestEscritura.ExecuteAsync();

                System.Diagnostics.Debug.WriteLine($"[Sheets] QR actualizado con éxito para la orden {idOrdenMain} en {celdaDestino}");

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al escribir QR en Sheets: {ex.Message}");
                return false;
            }
        }

        private int BuscarFilaPorId(IList<IList<object>> filas, string idOrdenMain)
        {
            if (filas == null) return -1;

            string idBuscado = idOrdenMain.Trim();

            for (int i = 0; i < filas.Count; i++)
            {
                if (filas[i].Count > 0 && filas[i][0] != null)
                {
                    string valorCelda = filas[i][0].ToString().Trim();
                    if (valorCelda == idBuscado)
                    {
                        return i + 1;
                    }
                }
            }

            return -1;
        }

        public async Task<string> NombrePestana(string idTienda)
        {
            var spreadsheetRequest = this.Service.Spreadsheets.Get(_spreadSheetId);
            var spreadsheetMetadata = await spreadsheetRequest.ExecuteAsync();

            var hojasVisibles = spreadsheetMetadata.Sheets
                .Where(s => s.Properties.Hidden != true)
                .OrderBy(s => s.Properties.Index)
                .ToList();

            DateTime hoy = DateTime.Now;
            string fechaHoyPadded = hoy.ToString("dd/MM");
            string fechaHoySimple = hoy.ToString("d/M");

            int indiceHoyEnLista = hojasVisibles.FindIndex(s =>
                s.Properties.Title.Trim() == fechaHoyPadded ||
                s.Properties.Title.Trim() == fechaHoySimple);

            if (indiceHoyEnLista == -1)
            {
                throw new Exception($"Error de estructura: No se encontró ninguna pestaña visible con la fecha de hoy ('{fechaHoyPadded}' o '{fechaHoySimple}') en la planilla de Google.");
            }

            var hojaHoy = hojasVisibles[indiceHoyEnLista];

            switch (idTienda)
            {
                case "999": // Flex HOY
                    System.Diagnostics.Debug.WriteLine($"[LOGIC] Flex HOY -> Pestaña encontrada: '{hojaHoy.Properties.Title}'");
                    return hojaHoy.Properties.Title;

                case "998": // Flex MAÑANA (izquierda de hoy)
                    int indiceIzquierda = indiceHoyEnLista - 1;

                    if (indiceIzquierda < 0)
                    {
                        throw new Exception($"Error de estructura: La pestaña de hoy ('{hojaHoy.Properties.Title}') es la primera de la izquierda, no hay ninguna pestaña a su izquierda para Flex Mañana.");
                    }

                    var hojaSiguiente = hojasVisibles[indiceIzquierda];

                    System.Diagnostics.Debug.WriteLine($"[LOGIC] Flex MAÑANA -> Pestaña a la izquierda encontrada: '{hojaSiguiente.Properties.Title}'");
                    return hojaSiguiente.Properties.Title;

                default:
                    throw new Exception("ID de tienda no reconocido para formato de pestaña.");
            }
        }

        public async Task<List<OrderFlex>> ObtenerOrdenesAbiertas(string idTienda)
        {
            List<OrderFlex> ordenesAbiertas = new List<OrderFlex>();

            string nombrePestana = await NombrePestana(idTienda);

            try
            {
                // Pedimos ambos bloques en una sola llamada a Google Sheets
                var batchRequest = this.Service.Spreadsheets.Values.BatchGet(_spreadSheetId);
                batchRequest.Ranges = new List<string>
                {
                    $"'{nombrePestana}'!C2:J", // Bloque izquierdo (Automáticos): C=Pedido(0), D=QR(1), G=Tienda(4), H=Zona(5), J=Problema(7)
                    $"'{nombrePestana}'!N2:U"  // Bloque derecho (Manual):        N=Pedido(0), O=QR(1), R=Zona(4), S=Tienda(5), U=Problema(7)
                };

                var batchResponse = await batchRequest.ExecuteAsync();
                var valoresIzquierda = batchResponse.ValueRanges[0].Values;
                var valoresDerecha = batchResponse.ValueRanges[1].Values;

                // 1. Procesar bloque izquierdo (C2:J - Automáticos: conservan Surf/Problema, pero omiten color de MallWeb)
                if (valoresIzquierda != null && valoresIzquierda.Count > 0)
                {
                    foreach (var fila in valoresIzquierda)
                    {
                        if (fila.Count > 0 && fila[0] != null && !string.IsNullOrWhiteSpace(fila[0].ToString()))
                        {
                            string idOrden = fila[0].ToString().Trim();
                            bool columnaD_Vacia = (fila.Count < 2 || fila[1] == null || string.IsNullOrWhiteSpace(fila[1].ToString()));

                            if (columnaD_Vacia)
                            {
                                string tienda = "";
                                string zona = "";

                                if (fila.Count > 4 && fila[4] != null)
                                {
                                    string tiendaRaw = fila[4].ToString().Trim();

                                    // En la sección automática ignoramos MallWeb para que no pinte su color, pero dejamos Surf (y otras)
                                    if (!tiendaRaw.Equals("MallWeb", StringComparison.OrdinalIgnoreCase))
                                    {
                                        tienda = tiendaRaw;
                                    }
                                }

                                // Zona en bloque izquierdo es columna H (índice 5 respecto a C)
                                if (fila.Count > 5 && fila[5] != null)
                                {
                                    zona = fila[5].ToString().Trim();
                                }

                                if (fila.Count > 7 && fila[7] != null)
                                {
                                    string problema = fila[7].ToString().Trim();
                                    if (problema == "Problema" || problema.Equals("TRUE", StringComparison.OrdinalIgnoreCase))
                                    {
                                        tienda = "Problema";
                                    }
                                }

                                ordenesAbiertas.Add(new OrderFlex
                                {
                                    id = idOrden,
                                    tienda = tienda,
                                    zona = zona
                                });
                            }
                        }
                    }
                }

                // 2. Procesar bloque derecho (N2:U - Manual: conservan todos los colores, incluido MallWeb)
                if (valoresDerecha != null && valoresDerecha.Count > 0)
                {
                    foreach (var fila in valoresDerecha)
                    {
                        if (fila.Count > 0 && fila[0] != null && !string.IsNullOrWhiteSpace(fila[0].ToString()))
                        {
                            string idOrden = fila[0].ToString().Trim();
                            bool columnaO_Vacia = (fila.Count < 2 || fila[1] == null || string.IsNullOrWhiteSpace(fila[1].ToString()));

                            if (columnaO_Vacia)
                            {
                                string tienda = "";
                                string zona = "";

                                // Zona en bloque derecho es columna R (índice 4 respecto a N)
                                if (fila.Count > 4 && fila[4] != null)
                                {
                                    zona = fila[4].ToString().Trim();
                                }

                                // Tienda en bloque derecho es columna S (índice 5 respecto a N)
                                if (fila.Count > 5 && fila[5] != null)
                                {
                                    tienda = fila[5].ToString().Trim();
                                }

                                if (fila.Count > 7 && fila[7] != null)
                                {
                                    string problema = fila[7].ToString().Trim();
                                    if (problema == "Problema" || problema.Equals("TRUE", StringComparison.OrdinalIgnoreCase))
                                    {
                                        tienda = "Problema";
                                    }
                                }

                                ordenesAbiertas.Add(new OrderFlex
                                {
                                    id = idOrden,
                                    tienda = tienda,
                                    zona = zona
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
                        motivoReal = $"ERROR 400: Petición incorrecta. Es muy probable que la pestaña '{nombrePestana}' NO exista en el documento, o los rangos 'C2:J' / 'N2:U' estén mal formateados.\nDetalle de Google: {ex.Error.Message}";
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