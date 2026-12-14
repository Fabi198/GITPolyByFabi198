using HtmlAgilityPack;
using System;
using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;

namespace GITPolyByFabi198.Services.GITServices
{
    internal static class GitOrderHtmlParser
    {
        private static readonly Regex RegexCheckoutId = new(@"[?&]id=(\d+)", RegexOptions.Compiled);
        private static readonly Regex RegexCheckoutHtml = new(@"checkout/?\?id=(\d+)", RegexOptions.Compiled);

        public static string ExtractTdValue(HtmlDocument doc, string headerText)
        {
            var node = doc.DocumentNode.SelectSingleNode($"//th[text()='{headerText}']/following-sibling::td");
            return node != null ? node.InnerText.Trim() : string.Empty;
        }

        public static string ExtraerIdListaEmpaque(HtmlDocument doc)
        {
            var nodos = doc.DocumentNode.SelectNodes("//a[contains(@href, 'checkout')]");
            if (nodos != null)
            {
                foreach (var n in nodos)
                {
                    string href = n.GetAttributeValue("href", "");
                    var match = RegexCheckoutId.Match(href);
                    if (match.Success)
                        return match.Groups[1].Value;
                }
            }

            var matchHtml = RegexCheckoutHtml.Match(doc.DocumentNode.OuterHtml);
            return matchHtml.Success ? matchHtml.Groups[1].Value : string.Empty;
        }

        public static string ExtraerIdDeActions(string actionsHtml)
        {
            var doc = new HtmlDocument();
            doc.LoadHtml(actionsHtml);
            var aTag = doc.DocumentNode.SelectSingleNode("//a");
            if (aTag != null)
            {
                string href = aTag.GetAttributeValue("href", "");
                int index = href.IndexOf("id=", StringComparison.OrdinalIgnoreCase);
                if (index != -1)
                    return href.Substring(index + 3);
            }
            return "000000";
        }

        public static string LimpiarHtml(string textoHtml)
        {
            if (string.IsNullOrWhiteSpace(textoHtml)) return string.Empty;
            var doc = new HtmlDocument();
            doc.LoadHtml(textoHtml);
            return WebUtility.HtmlDecode(doc.DocumentNode.InnerText).Trim();
        }

        public static (bool esPcOCombo, string tipoDetectado, string idArticulo, string nombrePrimerArticulo, string cantidadLimpia) ParsearArticulosOrden(HtmlDocument doc)
        {
            var filasArticulos = doc.DocumentNode.SelectNodes("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]");
            if (filasArticulos == null || filasArticulos.Count == 0)
                return (true, "Sin descripción", "", "Sin descripción", "");

            var primeraFila = filasArticulos[0];
            var celdaId = primeraFila.SelectSingleNode("./td[1]");
            var celdaNombre = primeraFila.SelectSingleNode("./td[2]");
            var inputCantidad = primeraFila.SelectSingleNode("./td[3]//input")
                                ?? primeraFila.SelectSingleNode(".//input[contains(@name, 'quantity')]");

            string idArticulo = celdaId != null ? WebUtility.HtmlDecode(celdaId.InnerText.Trim()) : "";
            string nombrePrimerArticulo = celdaNombre != null ? WebUtility.HtmlDecode(celdaNombre.InnerText.Trim()) : "Sin descripción";
            string cantidadRaw = inputCantidad != null ? inputCantidad.GetAttributeValue("value", "").Trim() : "";

            string cantidadLimpia = cantidadRaw;
            if (decimal.TryParse(cantidadRaw.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal cantNum))
            {
                cantidadLimpia = ((int)cantNum).ToString();
            }

            if (filasArticulos.Count >= 3)
            {
                bool tieneMother = false, tieneGabinete = false, tieneRam = false, tieneSolido = false, tieneMicro = false;

                foreach (var fila in filasArticulos)
                {
                    var nodoNombre = fila.SelectSingleNode("./td[2]");
                    if (nodoNombre == null) continue;

                    string nombre = WebUtility.HtmlDecode(nodoNombre.InnerText.Trim()).ToLowerInvariant();

                    if (nombre.Contains("mother") || nombre.Contains("placa madre")) tieneMother = true;
                    else if (nombre.Contains("gabinete") || nombre.Contains("kit gabinete")) tieneGabinete = true;
                    else if (nombre.Contains("memoria") || nombre.Contains("ram")) tieneRam = true;
                    else if (nombre.Contains("ssd") || nombre.Contains("solido") || nombre.Contains("sólido")) tieneSolido = true;
                    else if (nombre.Contains("intel") || nombre.Contains("amd") || nombre.Contains("microprocesador") || nombre.Contains("procesador")) tieneMicro = true;
                }

                if (tieneMother && tieneGabinete && tieneRam && tieneSolido && tieneMicro)
                    return (true, "PC", idArticulo, nombrePrimerArticulo, cantidadLimpia);

                if (tieneMicro && tieneRam && tieneMother)
                    return (true, "Combo", idArticulo, nombrePrimerArticulo, cantidadLimpia);
            }

            return (false, "", idArticulo, nombrePrimerArticulo, cantidadLimpia);
        }
    }
}