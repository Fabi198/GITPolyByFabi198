using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace GITPolyByFabi198.Services.OrderServices
{
    internal static class OrderListHelper
    {
        public static void ActualizarSeparadoresPorId(IList<OrdenModel> lista, bool esParaCategorias)
        {
            if (lista == null) return;

            for (int i = 0; i < lista.Count; i++)
            {
                bool mostrarLinea = i > 0 && !string.Equals(
                    lista[i].Id?.Trim(),
                    lista[i - 1].Id?.Trim(),
                    StringComparison.OrdinalIgnoreCase);

                if (esParaCategorias)
                    lista[i].TieneSeparadorCategorias = mostrarLinea;
                else
                    lista[i].TieneSeparadorAbiertas = mostrarLinea;
            }
        }

        public static List<CategoriaGrupo> ConstruirGruposCategorias(
            IEnumerable<OrdenModel> ordenes,
            IConfigurationService configService,
            ICategoryClassifier categoryClassifier)
        {
            var reglas = configService.CargarReglasCategorias()
                .OrderBy(r => r.Prioridad)
                .ToList();

            var buckets = reglas.ToDictionary(r => r.Clave, _ => new List<OrdenModel>());
            var tempMiscelaneous = new List<OrdenModel>();

            foreach (var orden in ordenes)
            {
                string clave = categoryClassifier.ClasificarDescripcion(orden.Descripcion, reglas);

                if (buckets.TryGetValue(clave, out var listaDestino))
                    listaDestino.Add(orden);
                else
                    tempMiscelaneous.Add(orden);
            }

            var gruposNuevos = new List<CategoriaGrupo>();

            foreach (var regla in reglas)
            {
                var ordenadas = buckets[regla.Clave]
                    .OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(o => o.Id)
                    .ToList();

                ActualizarSeparadoresPorId(ordenadas, esParaCategorias: true);

                gruposNuevos.Add(new CategoriaGrupo
                {
                    Clave = regla.Clave,
                    NombreMostrar = regla.NombreMostrar,
                    Ordenes = new ObservableCollection<OrdenModel>(ordenadas)
                });
            }

            var miscOrdenadas = tempMiscelaneous
                .OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase)
                .ThenBy(o => o.Id)
                .ToList();

            ActualizarSeparadoresPorId(miscOrdenadas, esParaCategorias: true);

            gruposNuevos.Add(new CategoriaGrupo
            {
                Clave = CategoryClassifier.CategoriaPorDefecto,
                NombreMostrar = CategoryClassifier.CategoriaPorDefecto,
                Ordenes = new ObservableCollection<OrdenModel>(miscOrdenadas)
            });

            return gruposNuevos;
        }
    }
}