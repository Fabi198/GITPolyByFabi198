using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class StockService
    {
        private readonly AuthService _authService = AuthService.Instance;

        public async Task<StockPrincipalResult> ConsultarStockPrincipalAsync(string articuloId)
        {
            if (string.IsNullOrWhiteSpace(articuloId))
                throw new ArgumentException("El ID de artículo no puede estar vacío.");

            string idLimpio = articuloId.Trim();
            string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
            string urlItemDetail = $"{baseUrl}/modulos/sales_orders/item_detail";

            var formData = new Dictionary<string, string>
            {
                { "id", idLimpio },
                { "currency", "2" },
                { "customer", "142" }
            };

            string html = await _authService.PostJsonFeederAsync(urlItemDetail, formData);
            if (string.IsNullOrWhiteSpace(html))
                throw new Exception("Respuesta vacía del servidor al consultar el artículo.");

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var tablas = doc.DocumentNode.SelectNodes("//table[contains(@class, 'grid')]");
            if (tablas == null || tablas.Count < 2)
                throw new Exception($"No se encontraron las tablas de stock para el artículo {idLimpio}.");

            var resultado = new StockPrincipalResult
            {
                ArticuloId = idLimpio,
                NombreArticulo = ExtraerTituloArticulo(doc, idLimpio)
            };

            // 1. TABLA STOCKS -> Buscamos la tabla por encabezados ("Depósito" y "Físico")
            HtmlNode tablaStocks = tablas.FirstOrDefault(t =>
                t.InnerText.IndexOf("Depósito", StringComparison.OrdinalIgnoreCase) >= 0 &&
                t.InnerText.IndexOf("Físico", StringComparison.OrdinalIgnoreCase) >= 0) ?? tablas[0];

            var filasStocks = tablaStocks.SelectNodes(".//tr");
            if (filasStocks != null)
            {
                foreach (var row in filasStocks)
                {
                    var cols = row.SelectNodes("./td | ./th");
                    if (cols == null || cols.Count < 6) continue;

                    string deposito = WebUtility.HtmlDecode(cols[0].InnerText)
                        .Replace('\u00A0', ' ')
                        .Trim();

                    if (deposito.Equals("Principal", StringComparison.OrdinalIgnoreCase))
                    {
                        resultado.Fisico = ParsearEntero(cols[1].InnerText);
                        resultado.Comprometido = ParsearEntero(cols[2].InnerText);
                        resultado.Disponible = ParsearEntero(cols[3].InnerText);
                        resultado.OC = ParsearEntero(cols[4].InnerText);
                        resultado.Proyectado = ParsearEntero(cols[5].InnerText);
                        break;
                    }
                }
            }

            // 2. TABLA COMPROMETIDOS -> Buscamos la tabla por encabezados ("Cliente" y "Comprometido")
            HtmlNode tablaComprometidos = tablas.FirstOrDefault(t =>
                t.InnerText.IndexOf("Cliente", StringComparison.OrdinalIgnoreCase) >= 0 &&
                t.InnerText.IndexOf("Comprometido", StringComparison.OrdinalIgnoreCase) >= 0) ?? tablas[1];

            int totalAmarillo = 0;
            int totalNaranjaSinCargar = 0;
            int totalNaranjaCargado = 0;
            int totalGris = 0;

            var filasComprometidos = tablaComprometidos.SelectNodes(".//tr");
            if (filasComprometidos != null)
            {
                foreach (var row in filasComprometidos)
                {
                    var cols = row.SelectNodes("./td");
                    if (cols == null || cols.Count < 3) continue;

                    string cliente = WebUtility.HtmlDecode(cols[0].InnerText).Replace('\u00A0', ' ').Trim();
                    if (cliente.Equals("Cliente", StringComparison.OrdinalIgnoreCase)) continue;
                    int cantComprometidaCliente = ParsearEntero(cols[1].InnerText);
                    string ordenesRaw = WebUtility.HtmlDecode(cols[2].InnerText).Replace('\u00A0', ' ').Trim();

                    var listaOrdenesIds = ordenesRaw
                        .Split(',')
                        .Select(o => o.Trim())
                        .Where(o => !string.IsNullOrEmpty(o))
                        .ToList();

                    var filaCliente = new ComprometidoClienteRow
                    {
                        Cliente = cliente,
                        Comprometido = cantComprometidaCliente
                    };

                    foreach (string orderId in listaOrdenesIds)
                    {
                        var infoOrden = await EvaluarOrdenParaStockAsync(
                            orderId,
                            idLimpio,
                            listaOrdenesIds.Count == 1 ? cantComprometidaCliente : (int?)null);

                        filaCliente.Ordenes.Add(infoOrden);

                        switch (infoOrden.Estado)
                        {
                            case EstadoCirculoOrden.Amarillo:
                                totalAmarillo += infoOrden.CantidadSinCargar;
                                break;
                            case EstadoCirculoOrden.Naranja:
                                totalNaranjaCargado += infoOrden.CantidadCargada;
                                break;
                            case EstadoCirculoOrden.MitadAmarilloNaranja:
                                totalNaranjaCargado += infoOrden.CantidadCargada;
                                totalNaranjaSinCargar += infoOrden.CantidadSinCargar;
                                break;
                            case EstadoCirculoOrden.Gris:
                                totalGris += infoOrden.CantidadCargada;
                                break;
                        }
                    }

                    resultado.FilasComprometidos.Add(filaCliente);
                }
            }

            // 3. FÓRMULAS FINALES
            resultado.FisicosSinOrden = resultado.Disponible + totalAmarillo + totalNaranjaSinCargar;
            resultado.ComprometidosYEnOrdenes = totalNaranjaCargado + totalGris;

            return resultado;
        }

        private async Task<OrdenConEstadoItem> EvaluarOrdenParaStockAsync(string orderId, string articuloId, int? cantidadFallbackCliente)
        {
            string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
            string urlFeeder = $"{baseUrl}/modulos/sales_orders/so_feeder";

            var formData = new Dictionary<string, string>
            {
                { "search", orderId },
                { "tg_paginate_orders_no", "1" }
            };

            string rowClass = "no_serials";
            try
            {
                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                using var jsonDoc = JsonDocument.Parse(jsonResponse);
                if (jsonDoc.RootElement.TryGetProperty("orders", out JsonElement orders) &&
                    orders.ValueKind == JsonValueKind.Array &&
                    orders.GetArrayLength() > 0)
                {
                    var primera = orders[0];
                    if (primera.TryGetProperty("__row_attributes", out JsonElement attrs) &&
                        attrs.TryGetProperty("class", out JsonElement cls))
                    {
                        rowClass = cls.GetString() ?? "no_serials";
                    }
                }
            }
            catch
            {
                rowClass = "no_serials";
            }

            // Consultamos so_check_out para saber cuántas unidades del artículo están cargadas y remanentes
            var (cargado, remanente) = await ObtenerCantidadesEnCheckOutAsync(orderId, articuloId);
            int totalEnOrden = cargado + remanente;

            // Si la orden aún no generó filas en so_check_out (0 y 0), resolvemos la cantidad pedida
            if (totalEnOrden == 0)
            {
                if (cantidadFallbackCliente.HasValue)
                {
                    remanente = cantidadFallbackCliente.Value;
                }
                else
                {
                    int cantEnPedido = await ObtenerCantidadEnOrdenVentaAsync(orderId, articuloId);
                    remanente = cantEnPedido > 0 ? cantEnPedido : 1;
                }
                totalEnOrden = remanente;
            }

            if (rowClass == "all_pls_closed")
            {
                int cantGris = totalEnOrden > 0 ? totalEnOrden : (cantidadFallbackCliente ?? 0);
                return new OrdenConEstadoItem
                {
                    OrdenId = orderId,
                    Estado = EstadoCirculoOrden.Gris,
                    CantidadCargada = cantGris,
                    CantidadSinCargar = 0,
                    TooltipEstado = $"Orden {orderId}: Cerrada/Preparada ({cantGris} un.)"
                };
            }

            if (rowClass == "in_progress")
            {
                if (remanente == 0 && cargado > 0)
                {
                    return new OrdenConEstadoItem
                    {
                        OrdenId = orderId,
                        Estado = EstadoCirculoOrden.Naranja,
                        CantidadCargada = cargado,
                        CantidadSinCargar = 0,
                        TooltipEstado = $"Orden {orderId}: En progreso - Artículo cargado ({cargado}/{cargado})"
                    };
                }
                else
                {
                    return new OrdenConEstadoItem
                    {
                        OrdenId = orderId,
                        Estado = EstadoCirculoOrden.MitadAmarilloNaranja,
                        CantidadCargada = cargado,
                        CantidadSinCargar = remanente,
                        TooltipEstado = $"Orden {orderId}: En progreso - Pendiente de cargar ({cargado} cargados, {remanente} sin cargar)"
                    };
                }
            }

            // Default: "no_serials" -> Amarillo
            int cantAmarilla = remanente > 0 ? remanente : (cantidadFallbackCliente ?? 0);
            return new OrdenConEstadoItem
            {
                OrdenId = orderId,
                Estado = EstadoCirculoOrden.Amarillo,
                CantidadCargada = 0,
                CantidadSinCargar = cantAmarilla,
                TooltipEstado = $"Orden {orderId}: Sin preparar ({cantAmarilla} un.)"
            };
        }

        private async Task<(int cargado, int remanente)> ObtenerCantidadesEnCheckOutAsync(string orderId, string articuloId)
        {
            try
            {
                string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
                string url = $"{baseUrl}/modulos/sales_orders/so_check_out/so_check_out?sales_order={orderId}";
                string html = await _authService.GetHtmlPageAsync(url);

                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                int onOrderCount = 0;
                int withoutOrderCount = 0;

                var packingTables = doc.DocumentNode.SelectNodes("//table[contains(@class, 'grid')]");
                if (packingTables != null)
                {
                    foreach (var table in packingTables)
                    {
                        var rows = table.SelectNodes(".//tr[position()>1]");
                        if (rows == null) continue;

                        foreach (var row in rows)
                        {
                            var cols = row.SelectNodes("./td");
                            if (cols == null || cols.Count <= 5) continue;

                            string currentArticleId = WebUtility.HtmlDecode(cols[0].InnerText).Replace('\u00A0', ' ').Trim();
                            if (!string.Equals(currentArticleId, articuloId, StringComparison.OrdinalIgnoreCase))
                                continue;

                            onOrderCount += ParsearEntero(cols[3].InnerText);
                            withoutOrderCount += ParsearEntero(cols[4].InnerText);
                        }
                    }
                }

                return (onOrderCount, withoutOrderCount);
            }
            catch
            {
                return (0, 0);
            }
        }

        private async Task<int> ObtenerCantidadEnOrdenVentaAsync(string orderId, string articuloId)
        {
            try
            {
                string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
                string url = $"{baseUrl}/modulos/sales_orders/show?id={orderId}";
                string html = await _authService.GetHtmlPageAsync(url);

                var doc = new HtmlDocument();
                doc.LoadHtml(html);

                var filas = doc.DocumentNode.SelectNodes("//table//tr");
                if (filas == null) return 0;

                int total = 0;
                foreach (var row in filas)
                {
                    var cols = row.SelectNodes("./td");
                    if (cols == null || cols.Count < 3) continue;

                    string idCol = WebUtility.HtmlDecode(cols[0].InnerText).Replace('\u00A0', ' ').Trim();
                    if (string.Equals(idCol, articuloId, StringComparison.OrdinalIgnoreCase))
                    {
                        total += ParsearEntero(cols[2].InnerText);
                    }
                }
                return total;
            }
            catch
            {
                return 0;
            }
        }

        private string ExtraerTituloArticulo(HtmlDocument doc, string articuloId)
        {
            var header = doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'descripcion')] | //h2 | //h3");
            if (header != null)
            {
                string txt = WebUtility.HtmlDecode(header.InnerText).Replace('\u00A0', ' ').Trim();
                if (!string.IsNullOrWhiteSpace(txt)) return txt;
            }
            return $"Artículo ID {articuloId}";
        }

        private int ParsearEntero(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return 0;
            string limpio = WebUtility.HtmlDecode(raw).Replace('\u00A0', ' ').Trim();
            if (int.TryParse(limpio, out int val)) return val;
            if (decimal.TryParse(limpio.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal dec))
                return (int)dec;
            return 0;
        }
    }
}