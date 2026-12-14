using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace GITPolyByFabi198.Services.LabelServices
{
    internal static class LabelParser
    {
        private static readonly Dictionary<string, string> Meses = new(StringComparer.OrdinalIgnoreCase)
        {
            { "ENE", "01" }, { "FEB", "02" }, { "MAR", "03" }, { "ABR", "04" },
            { "MAY", "05" }, { "JUN", "06" }, { "JUL", "07" }, { "AGO", "08" },
            { "SEP", "09" }, { "SET", "09" }, { "OCT", "10" }, { "NOV", "11" }, { "DIC", "12" }
        };

        private static readonly Regex RegexDespacharTexto = new(
            @"Despachar\s*:?\s*[^\d]{0,25}?(\d{1,2})\s*[/\-]\s*(ENE|FEB|MAR|ABR|MAY|JUN|JUL|AGO|SEP|SET|OCT|NOV|DIC)[A-Z]*\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RegexDespacharNum = new(
            @"Despachar\s*:?\s*[^\d]{0,25}?(\d{1,2})\s*/\s*(\d{1,2})(?:/\d{2,4})?\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RegexMesTexto = new(
            @"\b(\d{1,2})\s*[/\-\s]\s*(ENE|FEB|MAR|ABR|MAY|JUN|JUL|AGO|SEP|SET|OCT|NOV|DIC)[A-Z]*\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex RegexNumerico = new(
            @"\b(\d{1,2})/(\d{1,2})(?:/\d{2,4})?\b",
            RegexOptions.Compiled);

        public static string FormatearNombreEtiqueta(string namePdf)
        {
            if (string.IsNullOrWhiteSpace(namePdf))
                return "Sin Etiqueta";

            string nombreSinExt = Path.GetFileNameWithoutExtension(namePdf).Trim();
            string lower = nombreSinExt.ToLowerInvariant();

            if (lower.StartsWith("mercadoenvio") && nombreSinExt.Length >= 4)
            {
                return nombreSinExt.Substring(nombreSinExt.Length - 4);
            }

            if ((lower.StartsWith("e") || lower.StartsWith("i")) && nombreSinExt.Length >= 4)
            {
                return "E" + nombreSinExt.Substring(nombreSinExt.Length - 4).ToUpperInvariant();
            }

            // Devuelve el nombre limpio sin ".pdf" (ej. tracking completo de Correo Argentino: 190425G7TM281EC501)
            return nombreSinExt;
        }

        public static string ParsearFechaDeEtiqueta(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return "";

            string textoNorm = Regex.Replace(texto, @"\s+", " ");

            var matchDespacharTexto = RegexDespacharTexto.Match(textoNorm);
            if (matchDespacharTexto.Success && Meses.TryGetValue(matchDespacharTexto.Groups[2].Value, out string mes1))
            {
                return $"{matchDespacharTexto.Groups[1].Value.PadLeft(2, '0')}/{mes1}";
            }

            var matchDespacharNum = RegexDespacharNum.Match(textoNorm);
            if (matchDespacharNum.Success)
            {
                return $"{matchDespacharNum.Groups[1].Value.PadLeft(2, '0')}/{matchDespacharNum.Groups[2].Value.PadLeft(2, '0')}";
            }

            var matchMesTexto = RegexMesTexto.Match(textoNorm);
            if (matchMesTexto.Success && Meses.TryGetValue(matchMesTexto.Groups[2].Value, out string mes2))
            {
                return $"{matchMesTexto.Groups[1].Value.PadLeft(2, '0')}/{mes2}";
            }

            var matchNumerico = RegexNumerico.Match(textoNorm);
            if (matchNumerico.Success)
            {
                return $"{matchNumerico.Groups[1].Value.PadLeft(2, '0')}/{matchNumerico.Groups[2].Value.PadLeft(2, '0')}";
            }

            return "";
        }
    }
}