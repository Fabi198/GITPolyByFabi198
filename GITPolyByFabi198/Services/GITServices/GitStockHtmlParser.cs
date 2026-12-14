using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;

namespace GITPolyByFabi198.Services.GITServices
{
    internal static class GitStockHtmlParser
    {
        public static string LimpiarTexto(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            return WebUtility.HtmlDecode(raw).Replace('\u00A0', ' ').Trim();
        }

        public static int ParsearEntero(string raw)
        {
            string limpio = LimpiarTexto(raw);
            if (string.IsNullOrEmpty(limpio)) return 0;

            if (int.TryParse(limpio, out int val)) return val;
            if (decimal.TryParse(limpio.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal dec))
                return (int)dec;

            return 0;
        }

        public static string ExtraerTituloArticulo(HtmlDocument doc, string articuloId)
        {
            var header = doc.DocumentNode.SelectSingleNode("//div[contains(@class, 'descripcion')] | //h2 | //h3");
            if (header != null)
            {
                string txt = LimpiarTexto(header.InnerText);
                if (!string.IsNullOrWhiteSpace(txt)) return txt;
            }
            return $"Artículo ID {articuloId}";
        }

        public static (int fisico, int comprometido, int disponible, int oc, int proyectado) ExtraerStockDepositoPrincipal(HtmlNode tablaStocks)
        {
            var filas = tablaStocks?.SelectNodes(".//tr");
            if (filas == null) return (0, 0, 0, 0, 0);

            foreach (var row in filas)
            {
                var cols = row.SelectNodes("./td | ./th");
                if (cols == null || cols.Count < 6) continue;

                string deposito = LimpiarTexto(cols[0].InnerText);
                if (deposito.Equals("Principal", StringComparison.OrdinalIgnoreCase))
                {
                    return (
                        ParsearEntero(cols[1].InnerText),
                        ParsearEntero(cols[2].InnerText),
                        ParsearEntero(cols[3].InnerText),
                        ParsearEntero(cols[4].InnerText),
                        ParsearEntero(cols[5].InnerText)
                    );
                }
            }

            return (0, 0, 0, 0, 0);
        }

        public static List<(string cliente, int comprometido, List<string> ordenesIds)> ExtraerFilasComprometidos(HtmlNode tablaComprometidos)
        {
            var resultado = new List<(string, int, List<string>)>();
            var filas = tablaComprometidos?.SelectNodes(".//tr");
            if (filas == null) return resultado;

            foreach (var row in filas)
            {
                var cols = row.SelectNodes("./td");
                if (cols == null || cols.Count < 3) continue;

                string cliente = LimpiarTexto(cols[0].InnerText);
                if (cliente.Equals("Cliente", StringComparison.OrdinalIgnoreCase)) continue;

                int cantComprometida = ParsearEntero(cols[1].InnerText);
                string ordenesRaw = LimpiarTexto(cols[2].InnerText);

                var listaOrdenesIds = ordenesRaw
                    .Split(',')
                    .Select(o => o.Trim())
                    .Where(o => !string.IsNullOrEmpty(o))
                    .ToList();

                resultado.Add((cliente, cantComprometida, listaOrdenesIds));
            }

            return resultado;
        }

        public static (int cargado, int remanente) ExtraerCantidadesDeCheckOutHtml(string html, string articuloId)
        {
            if (string.IsNullOrWhiteSpace(html)) return (0, 0);

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            int onOrderCount = 0;
            int withoutOrderCount = 0;

            var packingTables = doc.DocumentNode.SelectNodes("//table[contains(@class, 'grid')]");
            if (packingTables == null) return (0, 0);

            foreach (var table in packingTables)
            {
                var rows = table.SelectNodes(".//tr[position()>1]");
                if (rows == null) continue;

                foreach (var row in rows)
                {
                    var cols = row.SelectNodes("./td");
                    if (cols == null || cols.Count <= 5) continue;

                    string currentArticleId = LimpiarTexto(cols[0].InnerText);
                    if (!string.Equals(currentArticleId, articuloId, StringComparison.OrdinalIgnoreCase))
                        continue;

                    onOrderCount += ParsearEntero(cols[3].InnerText);
                    withoutOrderCount += ParsearEntero(cols[4].InnerText);
                }
            }

            return (onOrderCount, withoutOrderCount);
        }

        public static int ExtraerCantidadDeOrdenVentaHtml(string html, string articuloId)
        {
            if (string.IsNullOrWhiteSpace(html)) return 0;

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            var filas = doc.DocumentNode.SelectNodes("//table//tr");
            if (filas == null) return 0;

            int total = 0;
            foreach (var row in filas)
            {
                var cols = row.SelectNodes("./td");
                if (cols == null || cols.Count < 3) continue;

                string idCol = LimpiarTexto(cols[0].InnerText);
                if (string.Equals(idCol, articuloId, StringComparison.OrdinalIgnoreCase))
                {
                    total += ParsearEntero(cols[2].InnerText);
                }
            }

            return total;
        }
    }
}