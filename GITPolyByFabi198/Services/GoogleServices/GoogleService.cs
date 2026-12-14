using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.ConfigServices;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.GoogleServices
{
    public class GoogleService : IGoogleService
    {
        private static readonly Lazy<GoogleService> _instance = new(() => new GoogleService(new ConfigurationService()));
        public static GoogleService Instance => _instance.Value;

        private readonly IConfigurationService _configService;
        private readonly string _jsonFilePath = "gitpolybyfabi198-a118ca377a08.json";
        private readonly string _applicationName = "GITPolyByFabi198";

        public SheetsService Service { get; private set; }

        public GoogleService(IConfigurationService configService)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            InitializeGoogleSheetsService();
        }

        private string ObtenerSpreadSheetId()
        {
            var config = _configService.CargarConfiguracion();
            if (config == null || string.IsNullOrWhiteSpace(config.SpreadSheetId))
                throw new InvalidOperationException("No hay un SpreadSheet ID configurado. Cargalo en la pantalla de Configuración.");

            return config.SpreadSheetId.Trim();
        }

        private void InitializeGoogleSheetsService()
        {
            try
            {
                GoogleCredential credential;
                using (var stream = new FileStream(_jsonFilePath, FileMode.Open, FileAccess.Read))
                {
                    credential = GoogleCredential.FromStream(stream)
                        .CreateScoped(SheetsService.Scope.Spreadsheets, SheetsService.Scope.Drive);
                }

                Service = new SheetsService(new BaseClientService.Initializer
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
                string spreadSheetId = ObtenerSpreadSheetId();
                string nombrePestana = await NombrePestana(idTienda);

                var batchRequest = Service.Spreadsheets.Values.BatchGet(spreadSheetId);
                batchRequest.Ranges = new List<string>
                {
                    $"'{nombrePestana}'!C:C",
                    $"'{nombrePestana}'!N:N"
                };

                var batchResponse = await batchRequest.ExecuteAsync();
                var filasBloque1 = batchResponse.ValueRanges[0].Values;
                var filasBloque2 = batchResponse.ValueRanges[1].Values;

                string celdaDestino = null;

                int fila1 = FlexSheetParser.BuscarFilaPorId(filasBloque1, idOrdenMain);
                if (fila1 != -1)
                {
                    celdaDestino = $"'{nombrePestana}'!D{fila1}";
                }
                else
                {
                    int fila2 = FlexSheetParser.BuscarFilaPorId(filasBloque2, idOrdenMain);
                    if (fila2 != -1)
                        celdaDestino = $"'{nombrePestana}'!O{fila2}";
                }

                if (string.IsNullOrEmpty(celdaDestino))
                {
                    System.Diagnostics.Debug.WriteLine($"[Sheets] No se encontró el ID {idOrdenMain} ni en la columna C ni en la columna N.");
                    return false;
                }

                var body = new ValueRange
                {
                    Values = new List<IList<object>> { new List<object> { textoQr } }
                };

                var requestEscritura = Service.Spreadsheets.Values.Update(body, spreadSheetId, celdaDestino);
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

        public async Task<string> NombrePestana(string idTienda)
        {
            string spreadSheetId = ObtenerSpreadSheetId();
            var spreadsheetMetadata = await Service.Spreadsheets.Get(spreadSheetId).ExecuteAsync();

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
                throw new Exception($"Error de estructura: No se encontró ninguna pestaña visible con la fecha de hoy ('{fechaHoyPadded}' o '{fechaHoySimple}') en la planilla de Google.");

            var hojaHoy = hojasVisibles[indiceHoyEnLista];

            switch (idTienda)
            {
                case "999":
                    return hojaHoy.Properties.Title;

                case "998":
                    int indiceIzquierda = indiceHoyEnLista - 1;
                    if (indiceIzquierda < 0)
                        throw new Exception($"Error de estructura: La pestaña de hoy ('{hojaHoy.Properties.Title}') es la primera de la izquierda, no hay ninguna pestaña a su izquierda para Flex Mañana.");

                    return hojasVisibles[indiceIzquierda].Properties.Title;

                default:
                    throw new Exception("ID de tienda no reconocido para formato de pestaña.");
            }
        }

        public async Task<List<OrderFlex>> ObtenerOrdenesAbiertas(string idTienda)
        {
            string spreadSheetId = ObtenerSpreadSheetId();
            string nombrePestana = await NombrePestana(idTienda);

            try
            {
                var batchRequest = Service.Spreadsheets.Values.BatchGet(spreadSheetId);
                batchRequest.Ranges = new List<string>
                {
                    $"'{nombrePestana}'!C2:J", // Bloque izquierdo (Automáticos): C=Pedido(0), D=QR(1), G=Tienda(4), H=Zona(5), J=Problema(7)
                    $"'{nombrePestana}'!N2:U"  // Bloque derecho (Manual):        N=Pedido(0), O=QR(1), R=Zona(4), S=Tienda(5), U=Problema(7)
                };

                var batchResponse = await batchRequest.ExecuteAsync();
                var ordenesAbiertas = new List<OrderFlex>();

                ordenesAbiertas.AddRange(FlexSheetParser.ParsearBloque(
                    batchResponse.ValueRanges[0].Values,
                    indiceZona: 5,
                    indiceTienda: 4,
                    ignorarMallWeb: true));

                ordenesAbiertas.AddRange(FlexSheetParser.ParsearBloque(
                    batchResponse.ValueRanges[1].Values,
                    indiceZona: 4,
                    indiceTienda: 5,
                    ignorarMallWeb: false));

                return ordenesAbiertas;
            }
            catch (Google.GoogleApiException ex)
            {
                string motivoReal = ex.HttpStatusCode switch
                {
                    HttpStatusCode.NotFound => "ERROR 404: No se encontró el archivo de Sheets. Revisá que el 'spreadsheetId' sea el correcto.",
                    HttpStatusCode.Forbidden => "ERROR 403: Acceso Denegado. Asegurate de haber compartido la planilla con el mail largo de la cuenta de servicio como Editor.",
                    HttpStatusCode.BadRequest => $"ERROR 400: Petición incorrecta. Es muy probable que la pestaña '{nombrePestana}' NO exista en el documento, o los rangos 'C2:J' / 'N2:U' estén mal formateados.\nDetalle de Google: {ex.Error?.Message}",
                    _ => $"Error de Google (HTTP {ex.HttpStatusCode}): {ex.Error?.Message ?? ex.Message}"
                };

                throw new Exception($"Fallo en la comunicación con Flex Sheets.\n\n{motivoReal}", ex);
            }
            catch (Exception ex)
            {
                throw new Exception($"Error interno en la aplicación al procesar los datos de Flex: {ex.Message}", ex);
            }
        }
    }
}