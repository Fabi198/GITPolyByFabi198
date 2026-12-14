using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;

namespace GITPolyByFabi198.Services.GoogleServices
{
    internal static class FlexSheetParser
    {
        public static List<OrderFlex> ParsearBloque(
            IList<IList<object>> filas,
            int indiceZona,
            int indiceTienda,
            bool ignorarMallWeb)
        {
            var resultado = new List<OrderFlex>();
            if (filas == null || filas.Count == 0)
                return resultado;

            foreach (var fila in filas)
            {
                string idOrden = ObtenerCelda(fila, 0);
                if (string.IsNullOrWhiteSpace(idOrden))
                    continue;

                string qr = ObtenerCelda(fila, 1);
                if (!string.IsNullOrWhiteSpace(qr))
                    continue; // Ya tiene QR cargado (cerrada)

                string tiendaRaw = ObtenerCelda(fila, indiceTienda);
                string tienda = (ignorarMallWeb && tiendaRaw.Equals("MallWeb", StringComparison.OrdinalIgnoreCase))
                    ? ""
                    : tiendaRaw;

                string zona = ObtenerCelda(fila, indiceZona);

                string problema = ObtenerCelda(fila, 7);
                if (problema == "Problema" || problema.Equals("TRUE", StringComparison.OrdinalIgnoreCase))
                {
                    tienda = "Problema";
                }

                resultado.Add(new OrderFlex
                {
                    id = idOrden,
                    tienda = tienda,
                    zona = zona
                });
            }

            return resultado;
        }

        public static int BuscarFilaPorId(IList<IList<object>> filas, string idOrden)
        {
            if (filas == null || string.IsNullOrWhiteSpace(idOrden))
                return -1;

            string idBuscado = idOrden.Trim();

            for (int i = 0; i < filas.Count; i++)
            {
                if (ObtenerCelda(filas[i], 0) == idBuscado)
                    return i + 1;
            }

            return -1;
        }

        private static string ObtenerCelda(IList<object> fila, int indice)
        {
            if (fila == null || fila.Count <= indice || fila[indice] == null)
                return string.Empty;

            return fila[indice].ToString().Trim();
        }
    }
}