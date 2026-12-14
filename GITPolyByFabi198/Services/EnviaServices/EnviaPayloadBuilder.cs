using System;
using System.Collections.Generic;
using System.Text.Json;

namespace GITPolyByFabi198.Services.EnviaServices
{
    internal static class EnviaPayloadBuilder
    {
        public static object BuildGeneratePayload(
            EnviaOrdenInfo info,
            JsonElement orderObj,
            JsonElement dest,
            JsonElement loc0,
            JsonElement pkg0,
            bool esSucursal,
            string branchCode,
            JsonElement? sucursalData)
        {
            var dims = pkg0.GetProperty("dimensions");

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

            object destinationPayload;

            if (esSucursal && !string.IsNullOrWhiteSpace(branchCode))
            {
                string latitudSucursal = null;
                string longitudSucursal = null;
                string localitySucursal = destCity;

                if (sucursalData.HasValue)
                {
                    var s = sucursalData.Value;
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

            return new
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
        }

        public static object BuildFulfillmentPayload(EnviaOrdenInfo info, JsonElement pkg0)
        {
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
                        itemsList.Add(new { id = ecartId, quantity = qty.ToString() });
                }
            }

            string companyNombre = info.Carrier.Equals("correoArgentino", StringComparison.OrdinalIgnoreCase)
                ? "Correo Argentino"
                : info.Carrier;

            string lengthUnit = GetStr(pkg0, "length_unit", "CM");
            string weightUnit = GetStr(pkg0, "weight_unit", "KG");

            return new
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
                            length = dims.TryGetProperty("length", out var l) ? l.GetRawText() : "15",
                            width = dims.TryGetProperty("width", out var wd) ? wd.GetRawText() : "15",
                            height = dims.TryGetProperty("height", out var h) ? h.GetRawText() : "10",
                            weight = pkg0.TryGetProperty("weight", out var w) ? w.GetRawText() : "1"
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
        }

        public static string GetStr(JsonElement el, string prop, string defaultVal = "")
        {
            if (el.ValueKind != JsonValueKind.Object) return defaultVal;
            if (!el.TryGetProperty(prop, out var val)) return defaultVal;
            if (val.ValueKind == JsonValueKind.String) return val.GetString() ?? defaultVal;
            if (val.ValueKind == JsonValueKind.Number) return val.GetRawText();
            return defaultVal;
        }
    }
}