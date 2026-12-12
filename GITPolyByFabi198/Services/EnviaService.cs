using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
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

    public class EnviaService
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private static readonly ConfigurationService _configService = new ConfigurationService();
        private const string S3BaseUrl = "https://s3.us-east-2.amazonaws.com/enviapaqueteria/";

        public static ConfigurationModel ObtenerConfiguracion()
        {
            return _configService.CargarConfiguracion();
        }

        public static string BearerToken
        {
            get
            {
                var config = _configService.CargarConfiguracion();
                if (config == null || string.IsNullOrWhiteSpace(config.EnviaToken))
                    throw new InvalidOperationException("No hay un Token / API Key de Envia.com configurado. Cargalo en la pantalla de Configuración.");

                return config.EnviaToken.Trim();
            }
        }

        /// <summary>
        /// Extrae el Shopify ID desde el HTML o texto de Notas Internas de GIT.
        /// Ej: "Orden desde Shopify ID: 19133827940625" -> "19133827940625"
        /// </summary>
        public static string ExtraerShopifyId(string notasInternas)
        {
            if (string.IsNullOrWhiteSpace(notasInternas)) return null;
            var match = Regex.Match(notasInternas, @"Shopify\s*ID\s*:\s*(\d+)", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value.Trim() : null;
        }

        /// <summary>
        /// Devuelve un HashSet con todos los Shopify IDs (order.identifier) en Envia.com
        /// cuyo método de envío sea Correo Argentino (domicilio o sucursal).
        /// </summary>
        public async Task<HashSet<string>> ObtenerShopifyIdsCorreoArgentinoAsync(int maxPaginas = 5)
        {
            var idsCorreo = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int page = 1; page <= maxPaginas; page++)
            {
                string url = $"https://queries.envia.com/orders?page={page}&limit=100";

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                request.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
                request.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");

                using var response = await _httpClient.SendAsync(request);
                response.EnsureSuccessStatusCode();

                string json = await response.Content.ReadAsStringAsync();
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

                    string identifier = GetStr(orderObj, "identifier");
                    if (string.IsNullOrWhiteSpace(identifier)) continue;

                    string shippingMethod = GetStr(orderObj, "shipping_method");
                    string carrierName = "";

                    if (orderObj.TryGetProperty("shipping_options", out JsonElement opts) &&
                        opts.ValueKind == JsonValueKind.Array && opts.GetArrayLength() > 0)
                    {
                        carrierName = GetStr(opts[0], "carrier_name");
                    }

                    bool esCorreoArgentino =
                        carrierName.Equals("correoArgentino", StringComparison.OrdinalIgnoreCase) ||
                        shippingMethod.IndexOf("Correo Argentino", StringComparison.OrdinalIgnoreCase) >= 0;

                    if (esCorreoArgentino)
                    {
                        idsCorreo.Add(identifier.Trim());
                    }
                }
            }

            return idsCorreo;
        }

        /// <summary>
        /// Flujo completo:
        /// 1. Busca la orden por Shopify ID en Envia.com.
        /// 2. Si está en "No preparado" (sin guía), crea el envío, registra en order-shipments y vincula con Shopify.
        /// 3. Descarga el PDF 10x15 desde S3 y devuelve la ruta local lista para imprimir.
        /// </summary>
        public async Task<(string rutaPdf, EnviaOrdenInfo info)> ObtenerOGenerarEtiquetaPdfAsync(string shopifyId, string carpetaDestino)
        {
            var info = await BuscarOrdenPorShopifyIdAsync(shopifyId);
            if (info == null)
                throw new Exception($"No se encontró la orden de Shopify ID {shopifyId} en Envia.com.");

            if (!info.TieneEtiqueta)
            {
                info = await GenerarGuiaYVincularAsync(info);
            }

            Directory.CreateDirectory(carpetaDestino);
            string numOrden = string.IsNullOrWhiteSpace(info.OrderNumberRaw) ? shopifyId : info.OrderNumberRaw;
            string nombreArchivo = $"Envia_{numOrden}_{info.TrackingNumber}.pdf";
            string rutaLocal = Path.Combine(carpetaDestino, nombreArchivo);

            byte[] pdfBytes = await _httpClient.GetByteArrayAsync(info.PdfUrl);
            await File.WriteAllBytesAsync(rutaLocal, pdfBytes);

            return (rutaLocal, info);
        }

        public async Task<EnviaOrdenInfo> BuscarOrdenPorShopifyIdAsync(string shopifyId)
        {
            if (string.IsNullOrWhiteSpace(shopifyId))
                return null;

            string idBuscado = shopifyId.Trim();
            string url = $"https://queries.envia.com/v4/orders?order_identifier={Uri.EscapeDataString(idBuscado)}";

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
            request.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");

            using var response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            string json = await response.Content.ReadAsStringAsync();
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
                if (!string.Equals(identifier, idBuscado, StringComparison.OrdinalIgnoreCase)) continue;

                return ParsearOrdenEnvia(item, idBuscado);
            }

            return null;
        }

        private EnviaOrdenInfo ParsearOrdenEnvia(JsonElement item, string shopifyId)
        {
            var orderObj = item.GetProperty("order");
            var info = new EnviaOrdenInfo
            {
                EnviaInternalId = item.TryGetProperty("id", out var eid) ? eid.GetInt64() : 0,
                ShopId = item.TryGetProperty("shop", out var shopEl) && shopEl.TryGetProperty("id", out var sid) ? sid.GetInt64() : 102096,
                ShopifyId = shopifyId,
                OrderNumber = orderObj.TryGetProperty("name", out var nameEl) ? nameEl.GetString() : "",
                OrderNumberRaw = orderObj.TryGetProperty("number", out var numEl) ? numEl.GetString() : "",
                ShippingMethod = orderObj.TryGetProperty("shipping_method", out var smEl) ? smEl.GetString() : "",
                RawOrderJson = item.GetRawText()
            };

            if (orderObj.TryGetProperty("shipping_options", out var opts) &&
                opts.ValueKind == JsonValueKind.Array && opts.GetArrayLength() > 0)
            {
                var opt0 = opts[0];
                info.Carrier = opt0.TryGetProperty("carrier_name", out var cn) ? cn.GetString() : "";
                info.Service = opt0.TryGetProperty("service_name", out var sn) ? sn.GetString() : "";
            }

            if (item.TryGetProperty("shipment_data", out var shipData) &&
                shipData.TryGetProperty("locations", out var locs) &&
                locs.ValueKind == JsonValueKind.Array && locs.GetArrayLength() > 0)
            {
                var loc0 = locs[0];
                if (loc0.TryGetProperty("packages", out var pkgs) &&
                    pkgs.ValueKind == JsonValueKind.Array && pkgs.GetArrayLength() > 0)
                {
                    var pkg0 = pkgs[0];
                    if (pkg0.TryGetProperty("shipment", out var shipment) &&
                        shipment.ValueKind == JsonValueKind.Object)
                    {
                        if (shipment.TryGetProperty("tracking_number", out var tnEl) && tnEl.ValueKind == JsonValueKind.String)
                            info.TrackingNumber = tnEl.GetString();

                        if (shipment.TryGetProperty("file", out var fileEl) && fileEl.ValueKind == JsonValueKind.String)
                        {
                            string relPath = fileEl.GetString()?.TrimStart('/');
                            if (!string.IsNullOrWhiteSpace(relPath))
                                info.PdfUrl = S3BaseUrl + relPath;
                        }
                    }
                }
            }

            return info;
        }

        private async Task<JsonElement?> ObtenerDatosSucursalAsync(string carrier, string countryCode, string branchCode)
        {
            if (string.IsNullOrWhiteSpace(branchCode)) return null;

            try
            {
                string url = $"https://queries.envia.com/branches/{Uri.EscapeDataString(carrier)}/{Uri.EscapeDataString(countryCode)}";
                using var req = new HttpRequestMessage(HttpMethod.Post, url);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
                req.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
                req.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");
                req.Content = new StringContent(
                    JsonSerializer.Serialize(new { branch_code = branchCode }),
                    Encoding.UTF8,
                    "application/json");

                using var resp = await _httpClient.SendAsync(req);
                if (!resp.IsSuccessStatusCode) return null;

                string json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                JsonElement lista = doc.RootElement.ValueKind == JsonValueKind.Array
                    ? doc.RootElement
                    : (doc.RootElement.TryGetProperty("data", out var d) ? d : default);

                if (lista.ValueKind != JsonValueKind.Array) return null;

                foreach (var b in lista.EnumerateArray())
                {
                    string code = GetStr(b, "branch_code");
                    if (string.IsNullOrWhiteSpace(code)) code = GetStr(b, "branchCode");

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
                    carriers = new[]
                    {
                        new { carrier_id = 127, carrier = carrier.ToLowerInvariant() }
                    }
                };

                using var req = new HttpRequestMessage(HttpMethod.Post, "https://queries.envia.com/user-carrier-ui-prompts/review");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
                req.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
                req.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");
                req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var resp = await _httpClient.SendAsync(req);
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
            var dims = pkg0.GetProperty("dimensions");
            long pkgId = pkg0.GetProperty("id").GetInt64();

            if (string.IsNullOrWhiteSpace(info.Carrier) || string.IsNullOrWhiteSpace(info.Service))
                throw new Exception($"La orden {info.OrderNumber} no tiene carrier/servicio asignado ({info.ShippingMethod}).");

            bool esSucursal =
                info.Service.IndexOf("suc", StringComparison.OrdinalIgnoreCase) >= 0 ||
                info.ShippingMethod.IndexOf("sucursal", StringComparison.OrdinalIgnoreCase) >= 0;

            string branchCode = GetStr(dest, "branch_code");
            if (string.IsNullOrWhiteSpace(branchCode))
                branchCode = GetStr(dest, "branchCode");

            if (string.IsNullOrWhiteSpace(branchCode))
            {
                string optRef = GetStr(orderObj, "shipping_option_reference");
                if (!string.IsNullOrWhiteSpace(optRef) && optRef.Contains("-"))
                {
                    branchCode = optRef.Split('-')[1].Trim();
                }
            }

            string origFirst = GetStr(loc0, "first_name", "Polytech SA");
            string origStreet = GetStr(loc0, "address_1", "Vidal");
            string origNumber = GetStr(loc0, "address_2", "3854");
            string origPostal = GetStr(loc0, "postal_code", "1429");
            string origCity = GetStr(loc0, "city", "Buenos Aires");
            string origState = GetStr(loc0, "state_code", "BA");
            string origCountry = GetStr(loc0, "country_code", "AR");
            string origId = GetStr(loc0, "id", "6261805");

            string destFirst = GetStr(dest, "first_name");
            string destLast = GetStr(dest, "last_name");
            string destFull = $"{destFirst} {destLast}".Trim();
            string destStreet = GetStr(dest, "address_1");
            string destNumber = GetStr(dest, "address_2", "S/N");
            string destPostal = GetStr(dest, "postal_code");
            string destCity = GetStr(dest, "city");
            string destState = GetStr(dest, "state_code");
            string destCountry = GetStr(dest, "country_code", "AR");
            string fullNameCliente = $"{destFull} - {destStreet}, C.P: {destPostal}";

            // 0. Paso previo que dispara el modal antes de generar
            await NotificarUiPromptsReviewAsync(info.Carrier);

            // Armamos destination idéntico al HAR real:
            // - Domicilio: incluye locationIden:null, is_favorite:null, latitude:null, longitude:null
            // - Sucursal: completa calle/altura/CP/ciudad/provincia de la sucursal + branchCode, latitude, longitude, delivery, locality, admission
            object destinationPayload;

            if (esSucursal && !string.IsNullOrWhiteSpace(branchCode))
            {
                string latitudSucursal = null;
                string longitudSucursal = null;
                string localitySucursal = destCity;

                var sucursal = await ObtenerDatosSucursalAsync(info.Carrier, destCountry, branchCode);
                if (sucursal.HasValue)
                {
                    var s = sucursal.Value;
                    string sStreet = GetStr(s, "street");
                    string sNum = GetStr(s, "number");
                    string sPostal = GetStr(s, "postal_code");
                    if (string.IsNullOrWhiteSpace(sPostal)) sPostal = GetStr(s, "postalCode");
                    string sCity = GetStr(s, "city");
                    string sState = GetStr(s, "state_code");
                    if (string.IsNullOrWhiteSpace(sState)) sState = GetStr(s, "stateCode");

                    if (!string.IsNullOrWhiteSpace(sStreet)) destStreet = sStreet;
                    if (!string.IsNullOrWhiteSpace(sNum)) destNumber = sNum;
                    if (!string.IsNullOrWhiteSpace(sPostal)) destPostal = sPostal;
                    if (!string.IsNullOrWhiteSpace(sCity)) destCity = sCity;
                    if (!string.IsNullOrWhiteSpace(sState)) destState = sState;

                    latitudSucursal = GetStr(s, "latitude", null);
                    longitudSucursal = GetStr(s, "longitude", null);
                    localitySucursal = GetStr(s, "locality", destCity);
                }

                destinationPayload = new
                {
                    number = destNumber,
                    postalCode = destPostal,
                    type = 2,
                    fullName = fullNameCliente,
                    category_id = 1,
                    name = destFull,
                    company = GetStr(dest, "company"),
                    lastName = destLast,
                    countryCode = destCountry,
                    firstName = destFirst,
                    country = destCountry,
                    email = GetStr(dest, "email"),
                    phone = GetStr(dest, "phone"),
                    phoneCode = destCountry,
                    city = destCity,
                    state = destState,
                    street = destStreet,
                    district = "",
                    stateCode = destState,
                    reference = GetStr(dest, "reference"),
                    category = 1,
                    streetNumber = "",
                    errors = false,
                    district_select = "",
                    city_select = "",
                    interior_number = "",
                    locationIden = (string)null,
                    shop_id = info.ShopId,
                    is_favorite = (bool?)null,
                    error = false,
                    branchCode = branchCode,
                    state_registration = "",
                    latitude = latitudSucursal,
                    longitude = longitudSucursal,
                    alias = "",
                    delivery = true,
                    locality = localitySucursal,
                    admission = true
                };
            }
            else
            {
                destinationPayload = new
                {
                    number = destNumber,
                    postalCode = destPostal,
                    type = 2,
                    fullName = fullNameCliente,
                    category_id = 1,
                    name = destFull,
                    company = GetStr(dest, "company"),
                    lastName = destLast,
                    countryCode = destCountry,
                    firstName = destFirst,
                    country = destCountry,
                    email = GetStr(dest, "email"),
                    phone = GetStr(dest, "phone"),
                    phoneCode = destCountry,
                    city = destCity,
                    state = destState,
                    street = destStreet,
                    district = "",
                    stateCode = destState,
                    reference = GetStr(dest, "reference"),
                    category = 1,
                    streetNumber = "",
                    errors = false,
                    district_select = "",
                    city_select = "",
                    interior_number = "",
                    locationIden = (string)null,
                    shop_id = info.ShopId,
                    is_favorite = (bool?)null,
                    error = false,
                    state_registration = "",
                    latitude = (double?)null,
                    longitude = (double?)null,
                    alias = ""
                };
            }

            // 1. Generar guía: POST https://api-private.envia.com/ship/generate?carrier=...
            var generatePayload = new
            {
                origin = new
                {
                    number = origNumber,
                    postalCode = origPostal,
                    type = 1,
                    address_id = origId,
                    fullName = $"{origFirst}  - {origStreet}, C.P: {origPostal}",
                    category_id = 1,
                    name = $"{info.OrderNumberRaw} - {origFirst} ",
                    company = "",
                    lastName = "",
                    countryCode = origCountry,
                    firstName = origFirst,
                    country = origCountry,
                    email = GetStr(loc0, "email", "noreply@envia.com"),
                    phone = GetStr(loc0, "phone", "1147016220"),
                    phoneCode = origCountry,
                    city = origCity,
                    state = origState,
                    street = origStreet,
                    district = "",
                    stateCode = origState,
                    reference = "",
                    category = 1,
                    streetNumber = "",
                    errors = false,
                    district_select = "",
                    city_select = "",
                    interior_number = "",
                    locationIden = (string)null,
                    shop_id = info.ShopId,
                    is_favorite = (bool?)null,
                    error = false,
                    state_registration = "",
                    latitude = (double?)null,
                    longitude = (double?)null,
                    alias = ""
                },
                destination = destinationPayload,
                packages = new[]
                {
                    new
                    {
                        type = GetStr(pkg0, "package_type_name", "box"),
                        content = GetStr(pkg0, "content", "Productos"),
                        amount = pkg0.TryGetProperty("amount", out var am) && am.ValueKind == JsonValueKind.Number ? am.GetInt32() : 1,
                        name = GetStr(pkg0, "package_name", "Compact Package"),
                        declaredValue = pkg0.TryGetProperty("declared_value", out var dv) && dv.ValueKind == JsonValueKind.Number ? dv.GetDouble() : 0,
                        lengthUnit = GetStr(pkg0, "length_unit", "CM"),
                        weightUnit = GetStr(pkg0, "weight_unit", "KG"),
                        weight = pkg0.TryGetProperty("weight", out var w) && w.ValueKind == JsonValueKind.Number ? w.GetDouble() : 0.3,
                        boxCode = GetStr(pkg0, "box_code"),
                        dimensions = new
                        {
                            length = dims.TryGetProperty("length", out var l) && l.ValueKind == JsonValueKind.Number ? l.GetInt32() : 15,
                            width = dims.TryGetProperty("width", out var wd) && wd.ValueKind == JsonValueKind.Number ? wd.GetInt32() : 15,
                            height = dims.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number ? h.GetInt32() : 10
                        }
                    }
                },
                settings = new
                {
                    currency = GetStr(orderObj, "currency", "ARS"),
                    printFormat = "PDF",
                    printSize = "STOCK_4X6"
                },
                shipment = new
                {
                    carrier = info.Carrier,
                    service = info.Service,
                    reverse_pickup = 0,
                    type = 1,
                    import = 0,
                    third_party = 0,
                    orderReference = info.OrderNumberRaw
                },
                ecommerce = new
                {
                    shop_id = info.ShopId,
                    order_id = info.EnviaInternalId,
                    order_identifier = info.ShopifyId,
                    order_name = info.OrderNumber,
                    order_number = info.OrderNumberRaw,
                    type_generate = "generate_modal"
                }
            };

            string urlGenerate = $"https://api-private.envia.com/ship/generate?carrier={Uri.EscapeDataString(info.Carrier)}";
            string jsonGenBody = JsonSerializer.Serialize(generatePayload);

            using var genReq = new HttpRequestMessage(HttpMethod.Post, urlGenerate);
            genReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
            genReq.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
            genReq.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");
            genReq.Content = new StringContent(jsonGenBody, Encoding.UTF8, "application/json");

            using var genResp = await _httpClient.SendAsync(genReq);
            string genRespText = await genResp.Content.ReadAsStringAsync();

            using var genDoc = JsonDocument.Parse(genRespText);
            if (genDoc.RootElement.TryGetProperty("meta", out var metaEl) &&
                metaEl.GetString() == "error")
            {
                throw new Exception($"Error de Envia.com al generar guía: {genRespText}");
            }

            var data0 = genDoc.RootElement.GetProperty("data")[0];
            info.TrackingNumber = data0.GetProperty("trackingNumber").GetString();
            info.PdfUrl = data0.GetProperty("label").GetString();

            // 2. Registrar envío en Envia.com: POST https://queries.envia.com/orders/{shopId}/{orderId}/fulfillment/order-shipments
            await RegistrarOrderShipmentPostAsync(info.ShopId, info.EnviaInternalId, pkgId, info.TrackingNumber);

            // 3. Registrar fulfillment en Shopify: POST https://queries.envia.com/tmp-fulfillment/{shopId}/{shopifyId}
            string fulfillmentId = await RegistrarFulfillmentShopifyAsync(info, pkg0);

            // 4. Actualizar order-shipments con fulfillment_id: PUT https://queries.envia.com/orders/{shopId}/{orderId}/fulfillment/order-shipments
            if (!string.IsNullOrWhiteSpace(fulfillmentId))
            {
                await ActualizarOrderShipmentPutAsync(info.ShopId, info.EnviaInternalId, info.TrackingNumber, fulfillmentId);
            }

            return info;
        }

        private async Task RegistrarOrderShipmentPostAsync(long shopId, long enviaOrderId, long packageId, string trackingNumber)
        {
            var payload = new
            {
                package_id = packageId,
                tracking_number = trackingNumber,
                fulfillment_status_id = 1,
                shipment_method = "normal"
            };

            string url = $"https://queries.envia.com/orders/{shopId}/{enviaOrderId}/fulfillment/order-shipments";
            using var req = new HttpRequestMessage(HttpMethod.Post, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
            req.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var resp = await _httpClient.SendAsync(req);
            resp.EnsureSuccessStatusCode();
        }

        private async Task<string> RegistrarFulfillmentShopifyAsync(EnviaOrdenInfo info, JsonElement pkg0)
        {
            string urlFulfillment = $"https://queries.envia.com/tmp-fulfillment/{info.ShopId}/{info.ShopifyId}";
            long pkgId = pkg0.GetProperty("id").GetInt64();
            string fulfillmentInfo = GetStr(pkg0.GetProperty("fulfillment"), "fulfillment_info");
            var dims = pkg0.GetProperty("dimensions");

            var itemsList = new List<object>();
            if (pkg0.TryGetProperty("products", out var prods) && prods.ValueKind == JsonValueKind.Array)
            {
                foreach (var p in prods.EnumerateArray())
                {
                    string ecartId = GetStr(p, "ecart_id");
                    int qty = p.TryGetProperty("quantity", out var qEl) && qEl.ValueKind == JsonValueKind.Number ? qEl.GetInt32() : 1;
                    if (!string.IsNullOrWhiteSpace(ecartId))
                    {
                        itemsList.Add(new { id = ecartId, quantity = qty.ToString() });
                    }
                }
            }

            string companyNombre = info.Carrier.Equals("correoArgentino", StringComparison.OrdinalIgnoreCase)
                ? "Correo Argentino"
                : info.Carrier;

            string lengthStr = dims.TryGetProperty("length", out var l) ? l.GetRawText() : "15";
            string widthStr = dims.TryGetProperty("width", out var wd) ? wd.GetRawText() : "15";
            string heightStr = dims.TryGetProperty("height", out var h) ? h.GetRawText() : "10";
            string weightStr = pkg0.TryGetProperty("weight", out var w) ? w.GetRawText() : "1";
            string lengthUnit = GetStr(pkg0, "length_unit", "CM");
            string weightUnit = GetStr(pkg0, "weight_unit", "KG");

            var payload = new
            {
                fulfillment = new
                {
                    tracking = new
                    {
                        number = info.TrackingNumber,
                        company = companyNombre,
                        url = $"https://envia.com/rastreo?label={info.TrackingNumber}&cntry_code=ar"
                    },
                    shippingMethod = info.Service,
                    shippingDate = DateTime.Now.ToString("yyyy-MM-dd"),
                    items = itemsList,
                    package = new
                    {
                        id = pkgId.ToString(),
                        fulfillmentInfo = fulfillmentInfo,
                        dimensions = new
                        {
                            length = lengthStr,
                            width = widthStr,
                            height = heightStr,
                            weight = weightStr
                        },
                        units = new
                        {
                            length = lengthUnit,
                            width = lengthUnit,
                            height = lengthUnit,
                            weight = weightUnit
                        }
                    },
                    fileUrl = info.PdfUrl
                },
                url = $"https://api.ecartapi.com/api/v2/orders/{info.ShopifyId}/fulfillments"
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, urlFulfillment);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
            req.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var resp = await _httpClient.SendAsync(req);
            resp.EnsureSuccessStatusCode();

            string respText = await resp.Content.ReadAsStringAsync();
            try
            {
                using var doc = JsonDocument.Parse(respText);
                if (doc.RootElement.TryGetProperty("fulfillment", out var fulObj))
                    return GetStr(fulObj, "id");
                if (doc.RootElement.TryGetProperty("data", out var dataObj))
                {
                    string idData = GetStr(dataObj, "id");
                    if (!string.IsNullOrWhiteSpace(idData)) return idData;
                    if (dataObj.TryGetProperty("fulfillment", out var fulInData))
                        return GetStr(fulInData, "id");
                }
                return GetStr(doc.RootElement, "id");
            }
            catch
            {
                return "";
            }
        }

        private async Task ActualizarOrderShipmentPutAsync(long shopId, long enviaOrderId, string trackingNumber, string fulfillmentId)
        {
            var payload = new
            {
                tracking_number = trackingNumber,
                fulfillment_status_id = 1,
                fulfillment_id = fulfillmentId,
                fulfillment_method = "normal"
            };

            string url = $"https://queries.envia.com/orders/{shopId}/{enviaOrderId}/fulfillment/order-shipments";
            using var req = new HttpRequestMessage(HttpMethod.Put, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", BearerToken);
            req.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using var resp = await _httpClient.SendAsync(req);
            resp.EnsureSuccessStatusCode();
        }

        private static string GetStr(JsonElement el, string prop, string defaultVal = "")
        {
            if (el.ValueKind != JsonValueKind.Object) return defaultVal;
            if (!el.TryGetProperty(prop, out var val)) return defaultVal;
            if (val.ValueKind == JsonValueKind.String) return val.GetString() ?? defaultVal;
            if (val.ValueKind == JsonValueKind.Number) return val.GetRawText();
            return defaultVal;
        }
    }
}