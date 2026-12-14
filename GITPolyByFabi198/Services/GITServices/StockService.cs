using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.GITServices
{
    public class StockService : IStockService
    {
        private readonly IAuthService _authService;

        public StockService() : this(AuthService.Instance) { }

        public StockService(IAuthService authService)
        {
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
        }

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

            HtmlNode tablaStocks = tablas.FirstOrDefault(t =>
                t.InnerText.IndexOf("Depósito", StringComparison.OrdinalIgnoreCase) >= 0 &&
                t.InnerText.IndexOf("Físico", StringComparison.OrdinalIgnoreCase) >= 0) ?? tablas[0];

            var (fisico, comprometido, disponible, oc, proyectado) =
                GitStockHtmlParser.ExtraerStockDepositoPrincipal(tablaStocks);

            var resultado = new StockPrincipalResult
            {
                ArticuloId = idLimpio,
                NombreArticulo = GitStockHtmlParser.ExtraerTituloArticulo(doc, idLimpio),
                Fisico = fisico,
                Comprometido = comprometido,
                Disponible = disponible,
                OC = oc,
                Proyectado = proyectado
            };

            HtmlNode tablaComprometidos = tablas.FirstOrDefault(t =>
                t.InnerText.IndexOf("Cliente", StringComparison.OrdinalIgnoreCase) >= 0 &&
                t.InnerText.IndexOf("Comprometido", StringComparison.OrdinalIgnoreCase) >= 0) ?? tablas[1];

            var filasCrudas = GitStockHtmlParser.ExtraerFilasComprometidos(tablaComprometidos);

            int totalAmarillo = 0;
            int totalNaranjaSinCargar = 0;
            int totalNaranjaCargado = 0;
            int totalGris = 0;

            using var semaforo = new SemaphoreSlim(4);

            foreach (var (cliente, cantComprometidaCliente, listaOrdenesIds) in filasCrudas)
            {
                int? fallbackCliente = listaOrdenesIds.Count == 1 ? cantComprometidaCliente : null;

                var tareasOrdenes = listaOrdenesIds.Select(async orderId =>
                {
                    await semaforo.WaitAsync();
                    try
                    {
                        return await EvaluarOrdenParaStockAsync(orderId, idLimpio, fallbackCliente);
                    }
                    finally
                    {
                        semaforo.Release();
                    }
                });

                var ordenesEvaluadas = await Task.WhenAll(tareasOrdenes);

                var filaCliente = new ComprometidoClienteRow
                {
                    Cliente = cliente,
                    Comprometido = cantComprometidaCliente
                };

                foreach (var infoOrden in ordenesEvaluadas)
                {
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

            resultado.FisicosSinOrden = resultado.Disponible + totalAmarillo + totalNaranjaSinCargar;
            resultado.ComprometidosYEnOrdenes = totalNaranjaCargado + totalGris;

            return resultado;
        }

        private async Task<OrdenConEstadoItem> EvaluarOrdenParaStockAsync(string orderId, string articuloId, int? cantidadFallbackCliente)
        {
            string rowClass = await ObtenerClaseFilaOrdenAsync(orderId);
            var (cargado, remanente) = await ObtenerCantidadesEnCheckOutAsync(orderId, articuloId);
            int totalEnOrden = cargado + remanente;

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

                return new OrdenConEstadoItem
                {
                    OrdenId = orderId,
                    Estado = EstadoCirculoOrden.MitadAmarilloNaranja,
                    CantidadCargada = cargado,
                    CantidadSinCargar = remanente,
                    TooltipEstado = $"Orden {orderId}: En progreso - Pendiente de cargar ({cargado} cargados, {remanente} sin cargar)"
                };
            }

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

        private async Task<string> ObtenerClaseFilaOrdenAsync(string orderId)
        {
            try
            {
                string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
                string urlFeeder = $"{baseUrl}/modulos/sales_orders/so_feeder";
                var formData = new Dictionary<string, string>
                {
                    { "search", orderId },
                    { "tg_paginate_orders_no", "1" }
                };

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
                        return cls.GetString() ?? "no_serials";
                    }
                }
            }
            catch
            {
                // Fallback por defecto
            }

            return "no_serials";
        }

        private async Task<(int cargado, int remanente)> ObtenerCantidadesEnCheckOutAsync(string orderId, string articuloId)
        {
            try
            {
                string baseUrl = UrlModel.BaseUrl.TrimEnd('/');
                string html = await _authService.GetHtmlPageAsync($"{baseUrl}/modulos/sales_orders/so_check_out/so_check_out?sales_order={orderId}");
                return GitStockHtmlParser.ExtraerCantidadesDeCheckOutHtml(html, articuloId);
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
                string html = await _authService.GetHtmlPageAsync($"{baseUrl}/modulos/sales_orders/show?id={orderId}");
                return GitStockHtmlParser.ExtraerCantidadDeOrdenVentaHtml(html, articuloId);
            }
            catch
            {
                return 0;
            }
        }
    }
}