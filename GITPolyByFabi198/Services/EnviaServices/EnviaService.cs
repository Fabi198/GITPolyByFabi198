using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Services.ConfigServices;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.EnviaServices
{
    public class EnviaOrdenInfo
    {
        public long EnviaInternalId { get; set; }
        public long ShopId { get; set; } = 102096;
        public string ShopifyId { get; set; } = "";
        public string OrderNumber { get; set; } = "";     // Ej: #4086
        public string OrderNumberRaw { get; set; } = "";  // Ej: 4086
        public string TrackingNumber { get; set; } = "";
        public string Carrier { get; set; } = "";
        public string Service { get; set; } = "";
        public string ShippingMethod { get; set; } = "";
        public string PdfUrl { get; set; } = "";
        public bool TieneEtiqueta => !string.IsNullOrWhiteSpace(PdfUrl);
        public string RawOrderJson { get; set; } = "";
    }

    public class EnviaService : IEnviaService
    {
        private const string S3BaseUrl = "https://s3.us-east-2.amazonaws.com/enviapaqueteria/";
        private static readonly Regex RegexShopifyId = new(@"Shopify\s*ID\s*:\s*(\d+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly EnviaApiClient _apiClient;

        public EnviaService() : this(new ConfigurationService()) { }

        public EnviaService(IConfigurationService configService)
        {
            _apiClient = new EnviaApiClient(configService);
        }

        public static string ExtraerShopifyId(string notasInternas)
        {
            if (string.IsNullOrWhiteSpace(notasInternas)) return null;
            var match = RegexShopifyId.Match(notasInternas);
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        public async Task<HashSet<string>> ObtenerShopifyIdsCorreoArgentinoAsync(int maxPaginas = 5)
        {
            var idsCorreo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int page = 1; page <= maxPaginas; page++)
            {
                string json = await _apiClient.GetStringAsync($"https://queries.envia.com/orders?page={page}&limit=100");
                using var doc = JsonDocument.Parse(json);

                if (!doc.RootElement.TryGetProperty("orders_info", out JsonElement ordersArray) ||
                    ordersArray.ValueKind != JsonValueKind.Array ||
                    ordersArray.GetArrayLength() == 0)
                {
                    break;
                }

                foreach (var item in ordersArray.EnumerateArray())
                {
                    if (!item.TryGetProperty("order", out JsonElement orderObj)) continue;

                    string identifier = EnviaPayloadBuilder.GetStr(orderObj, "identifier");
                    if (string.IsNullOrWhiteSpace(identifier)) continue;

                    string shippingMethod = EnviaPayloadBuilder.GetStr(orderObj, "shipping_method");
                    string carrierName = "";

                    if (orderObj.TryGetProperty("shipping_options", out JsonElement opts) &&
                        opts.ValueKind == JsonValueKind.Array && opts.GetArrayLength() > 0)
                    {
                        carrierName = EnviaPayloadBuilder.GetStr(opts[0], "carrier_name");
                    }

                    bool esCorreoArgentino =
                        carrierName.Equals("correoArgentino", StringComparison.OrdinalIgnoreCase) ||
                        shippingMethod.IndexOf("Correo Argentino", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (esCorreoArgentino)
                        idsCorreo.Add(identifier.Trim());
                }
            }

            return idsCorreo;
        }

        public async Task<(string rutaPdf, EnviaOrdenInfo info)> ObtenerOGenerarEtiquetaPdfAsync(string shopifyId, string carpetaDestino)
        {
            var info = await BuscarOrdenPorShopifyIdAsync(shopifyId);
            if (info == null)
                throw new Exception($"No se encontró la orden de Shopify ID {shopifyId} en Envia.com.");

            if (!info.TieneEtiqueta)
                info = await GenerarGuiaYVincularAsync(info);

            Directory.CreateDirectory(carpetaDestino);
            string numOrden = string.IsNullOrWhiteSpace(info.OrderNumberRaw) ? shopifyId : info.OrderNumberRaw;
            string rutaLocal = Path.Combine(carpetaDestino, $"Envia_{numOrden}_{info.TrackingNumber}.pdf");

            byte[] pdfBytes = await _apiClient.DownloadBytesAsync(info.PdfUrl);
            await File.WriteAllBytesAsync(rutaLocal, pdfBytes);

            return (rutaLocal, info);
        }

        public async Task<EnviaOrdenInfo> BuscarOrdenPorShopifyIdAsync(string shopifyId)
        {
            if (string.IsNullOrWhiteSpace(shopifyId))
                return null;

            string idBuscado = shopifyId.Trim();
            string json = await _apiClient.GetStringAsync($"https://queries.envia.com/v4/orders?order_identifier={Uri.EscapeDataString(idBuscado)}");
            using var doc = JsonDocument.Parse(json);

            JsonElement lista = doc.RootElement.ValueKind == JsonValueKind.Array
                ? doc.RootElement
                : (doc.RootElement.TryGetProperty("orders_info", out var arr) ? arr : default);

            if (lista.ValueKind != JsonValueKind.Array)
                return null;

            foreach (var item in lista.EnumerateArray())
            {
                if (!item.TryGetProperty("order", out var orderObj)) continue;

                string identifier = orderObj.TryGetProperty("identifier", out var idEl) ? idEl.GetString() : null;
                if (string.Equals(identifier, idBuscado, StringComparison.OrdinalIgnoreCase))
                    return ParsearOrdenEnvia(item, idBuscado);
            }

            return null;
        }

        private static EnviaOrdenInfo ParsearOrdenEnvia(JsonElement item, string shopifyId)
        {
            var orderObj = item.GetProperty("order");
            var info = new EnviaOrdenInfo
            {
                EnviaInternalId = item.TryGetProperty("id", out var eid) ? eid.GetInt64() : 0,
                ShopId = item.TryGetProperty("shop", out var shopEl) && shopEl.TryGetProperty("id", out var sid) ? sid.GetInt64() : 102096,
                ShopifyId = shopifyId,
                OrderNumber = EnviaPayloadBuilder.GetStr(orderObj, "name"),
                OrderNumberRaw = EnviaPayloadBuilder.GetStr(orderObj, "number"),
                ShippingMethod = EnviaPayloadBuilder.GetStr(orderObj, "shipping_method"),
                RawOrderJson = item.GetRawText()
            };

            if (orderObj.TryGetProperty("shipping_options", out var opts) &&
                opts.ValueKind == JsonValueKind.Array && opts.GetArrayLength() > 0)
            {
                info.Carrier = EnviaPayloadBuilder.GetStr(opts[0], "carrier_name");
                info.Service = EnviaPayloadBuilder.GetStr(opts[0], "service_name");
            }

            if (item.TryGetProperty("shipment_data", out var shipData) &&
                shipData.TryGetProperty("locations", out var locs) &&
                locs.ValueKind == JsonValueKind.Array && locs.GetArrayLength() > 0 &&
                locs[0].TryGetProperty("packages", out var pkgs) &&
                pkgs.ValueKind == JsonValueKind.Array && pkgs.GetArrayLength() > 0 &&
                pkgs[0].TryGetProperty("shipment", out var shipment) &&
                shipment.ValueKind == JsonValueKind.Object)
            {
                info.TrackingNumber = EnviaPayloadBuilder.GetStr(shipment, "tracking_number");
                string relPath = EnviaPayloadBuilder.GetStr(shipment, "file").TrimStart('/');
                if (!string.IsNullOrWhiteSpace(relPath))
                    info.PdfUrl = S3BaseUrl + relPath;
            }

            return info;
        }

        private async Task<JsonElement?> ObtenerDatosSucursalAsync(string carrier, string countryCode, string branchCode)
        {
            if (string.IsNullOrWhiteSpace(branchCode)) return null;

            try
            {
                string url = $"https://queries.envia.com/branches/{Uri.EscapeDataString(carrier)}/{Uri.EscapeDataString(countryCode)}";
                string json = await _apiClient.PostJsonAsync(url, new { branch_code = branchCode }, ensureSuccess: false);
                if (string.IsNullOrWhiteSpace(json)) return null;

                using var doc = JsonDocument.Parse(json);
                JsonElement lista = doc.RootElement.ValueKind == JsonValueKind.Array
                    ? doc.RootElement
                    : (doc.RootElement.TryGetProperty("data", out var d) ? d : default);

                if (lista.ValueKind != JsonValueKind.Array) return null;

                foreach (var b in lista.EnumerateArray())
                {
                    string code = EnviaPayloadBuilder.GetStr(b, "branch_code");
                    if (string.IsNullOrWhiteSpace(code)) code = EnviaPayloadBuilder.GetStr(b, "branchCode");

                    if (string.Equals(code, branchCode, StringComparison.OrdinalIgnoreCase))
                        return b.Clone();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Envia Branches] No se pudo consultar sucursal {branchCode}: {ex.Message}");
            }

            return null;
        }

        private async Task NotificarUiPromptsReviewAsync(string carrier)
        {
            try
            {
                var payload = new
                {
                    carriers = new[] { new { carrier_id = 127, carrier = carrier.ToLowerInvariant() } }
                };
                await _apiClient.PostJsonAsync("https://queries.envia.com/user-carrier-ui-prompts/review", payload, ensureSuccess: false);
            }
            catch { }
        }

        private async Task<EnviaOrdenInfo> GenerarGuiaYVincularAsync(EnviaOrdenInfo info)
        {
            using var doc = JsonDocument.Parse(info.RawOrderJson);
            var root = doc.RootElement;
            var orderObj = root.GetProperty("order");
            var shipData = root.GetProperty("shipment_data");
            var dest = shipData.GetProperty("shipping_address");
            var loc0 = shipData.GetProperty("locations")[0];
            var pkg0 = loc0.GetProperty("packages")[0];
            long pkgId = pkg0.GetProperty("id").GetInt64();

            if (string.IsNullOrWhiteSpace(info.Carrier) || string.IsNullOrWhiteSpace(info.Service))
                throw new Exception($"La orden {info.OrderNumber} no tiene carrier/servicio asignado ({info.ShippingMethod}).");

            bool esSucursal =
                info.Service.IndexOf("suc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                info.ShippingMethod.IndexOf("sucursal", StringComparison.OrdinalIgnoreCase) >= 0;

            string branchCode = ExtraerBranchCode(dest, orderObj);
            string destCountry = EnviaPayloadBuilder.GetStr(dest, "country_code", "AR");

            await NotificarUiPromptsReviewAsync(info.Carrier);

            JsonElement? sucursal = (esSucursal && !string.IsNullOrWhiteSpace(branchCode))
                ? await ObtenerDatosSucursalAsync(info.Carrier, destCountry, branchCode)
                : null;

            var generatePayload = EnviaPayloadBuilder.BuildGeneratePayload(info, orderObj, dest, loc0, pkg0, esSucursal, branchCode, sucursal);
            string genRespText = await _apiClient.PostJsonAsync(
                $"https://api-private.envia.com/ship/generate?carrier={Uri.EscapeDataString(info.Carrier)}",
                generatePayload,
                ensureSuccess: false);

            using var genDoc = JsonDocument.Parse(genRespText);
            if (genDoc.RootElement.TryGetProperty("meta", out var metaEl) && metaEl.GetString() == "error")
                throw new Exception($"Error de Envia.com al generar guía: {genRespText}");

            var data0 = genDoc.RootElement.GetProperty("data")[0];
            info.TrackingNumber = data0.GetProperty("trackingNumber").GetString();
            info.PdfUrl = data0.GetProperty("label").GetString();

            // 2. Registrar envío en Envia.com
            await _apiClient.PostJsonAsync(
                $"https://queries.envia.com/orders/{info.ShopId}/{info.EnviaInternalId}/fulfillment/order-shipments",
                new { package_id = pkgId, tracking_number = info.TrackingNumber, fulfillment_status_id = 1, shipment_method = "normal" });

            // 3. Registrar fulfillment en Shopify
            string fulfillmentId = await RegistrarFulfillmentShopifyAsync(info, pkg0);

            // 4. Actualizar order-shipments con fulfillment_id
            if (!string.IsNullOrWhiteSpace(fulfillmentId))
            {
                await _apiClient.PutJsonAsync(
                    $"https://queries.envia.com/orders/{info.ShopId}/{info.EnviaInternalId}/fulfillment/order-shipments",
                    new { tracking_number = info.TrackingNumber, fulfillment_status_id = 1, fulfillment_id = fulfillmentId, fulfillment_method = "normal" });
            }

            return info;
        }

        private static string ExtraerBranchCode(JsonElement dest, JsonElement orderObj)
        {
            string branchCode = EnviaPayloadBuilder.GetStr(dest, "branch_code");
            if (string.IsNullOrWhiteSpace(branchCode))
                branchCode = EnviaPayloadBuilder.GetStr(dest, "branchCode");

            if (string.IsNullOrWhiteSpace(branchCode))
            {
                string optRef = EnviaPayloadBuilder.GetStr(orderObj, "shipping_option_reference");
                if (!string.IsNullOrWhiteSpace(optRef) && optRef.Contains("-"))
                    branchCode = optRef.Split('-')[1].Trim();
            }

            return branchCode;
        }

        private async Task<string> RegistrarFulfillmentShopifyAsync(EnviaOrdenInfo info, JsonElement pkg0)
        {
            var payload = EnviaPayloadBuilder.BuildFulfillmentPayload(info, pkg0);
            string respText = await _apiClient.PostJsonAsync($"https://queries.envia.com/tmp-fulfillment/{info.ShopId}/{info.ShopifyId}", payload);

            try
            {
                using var doc = JsonDocument.Parse(respText);
                if (doc.RootElement.TryGetProperty("fulfillment", out var fulObj))
                    return EnviaPayloadBuilder.GetStr(fulObj, "id");
                if (doc.RootElement.TryGetProperty("data", out var dataObj))
                {
                    string idData = EnviaPayloadBuilder.GetStr(dataObj, "id");
                    if (!string.IsNullOrWhiteSpace(idData)) return idData;
                    if (dataObj.TryGetProperty("fulfillment", out var fulInData))
                        return EnviaPayloadBuilder.GetStr(fulInData, "id");
                }
                return EnviaPayloadBuilder.GetStr(doc.RootElement, "id");
            }
            catch
            {
                return "";
            }
        }
    }
}