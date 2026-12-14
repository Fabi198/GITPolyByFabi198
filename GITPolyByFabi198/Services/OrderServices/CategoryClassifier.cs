using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GITPolyByFabi198.Services.OrderServices
{
    public class CategoryClassifier : ICategoryClassifier
    {
        public const string CategoriaPorDefecto = "Miscelaneous";

        private static readonly Regex RegexSufijoFecha = new(@"\s*\[\d{2}/\d{2}\]\s*$", RegexOptions.Compiled);

        public string ClasificarDescripcion(string descripcionOriginal, IEnumerable<CategoriaRegla> reglas)
        {
            if (string.IsNullOrWhiteSpace(descripcionOriginal) || reglas == null)
                return CategoriaPorDefecto;

            string descLimpia = RegexSufijoFecha.Replace(descripcionOriginal, "").Trim();
            string desc = NormalizarTexto(descLimpia);

            foreach (var regla in reglas.OrderBy(r => r.Prioridad))
            {
                bool coincideInclusion = regla.Incluir != null && regla.Incluir.Any(palabra =>
                {
                    string p = NormalizarTexto(palabra);
                    return !string.IsNullOrEmpty(p) && Regex.IsMatch(desc, $@"\b{Regex.Escape(p)}\b");
                });

                if (!coincideInclusion)
                    continue;

                bool tieneExclusion = regla.Excluir != null && regla.Excluir.Any(exc =>
                {
                    string e = NormalizarTexto(exc);
                    return !string.IsNullOrEmpty(e) && desc.Contains(e);
                });

                if (tieneExclusion)
                {
                    bool salvada = regla.ExcepcionesExclusion != null && regla.ExcepcionesExclusion.Any(excep =>
                    {
                        string s = NormalizarTexto(excep);
                        return !string.IsNullOrEmpty(s) && desc.Contains(s);
                    });

                    if (!salvada)
                        continue;
                }

                return regla.Clave;
            }

            return CategoriaPorDefecto;
        }

        private static string NormalizarTexto(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto)) return string.Empty;

            string formD = texto.ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);

            foreach (char c in formD)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }

            return sb.ToString().Normalize(NormalizationForm.FormC).Trim();
        }
    }
}