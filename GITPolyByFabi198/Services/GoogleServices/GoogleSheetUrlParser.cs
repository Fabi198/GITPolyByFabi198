using System;

namespace GITPolyByFabi198.Services.GoogleServices
{
    public static class GoogleSheetUrlParser
    {
        public static string ExtraerSpreadSheetId(string urlOId)
        {
            if (string.IsNullOrWhiteSpace(urlOId))
                return string.Empty;

            if (urlOId.Contains("/d/", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    int inicio = urlOId.IndexOf("/d/", StringComparison.OrdinalIgnoreCase) + 3;
                    int fin = urlOId.IndexOf("/", inicio, StringComparison.Ordinal);
                    if (fin == -1) fin = urlOId.Length;

                    return urlOId.Substring(inicio, fin - inicio);
                }
                catch
                {
                    return "URL Inválida o Malformada";
                }
            }

            return urlOId.Trim();
        }
    }
}