using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GITPolyByFabi198.Services.OrderServices
{
    public class WeeklyHistoryRepository : IWeeklyHistoryRepository
    {
        private static readonly Regex RegexMarcaCierre = new(@"\s*\[\d{2}:\d{2}:\d{2}\s+\d{2}/\d{2}/\d{4}\]$", RegexOptions.Compiled);
        private static readonly JsonSerializerOptions OpcionesJson = new() { WriteIndented = true };

        private readonly string _carpetaHistorial;
        private readonly string _archivoSemanal;
        private List<OrdenModel> _historialSemanalCompleto = new();

        public WeeklyHistoryRepository()
            : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HistorialSemanal"))
        {
        }

        public WeeklyHistoryRepository(string carpetaHistorial)
        {
            _carpetaHistorial = carpetaHistorial;
            _archivoSemanal = Path.Combine(_carpetaHistorial, "ordenes_cerradas_semanal.json");
        }

        public IReadOnlyList<OrdenModel> InicializarYCargar()
        {
            try
            {
                if (!Directory.Exists(_carpetaHistorial))
                    Directory.CreateDirectory(_carpetaHistorial);

                string carpetaDiariaVieja = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "HistorialDiario");
                var listaAcumulada = new List<OrdenModel>();
                DateTime limite7Dias = DateTime.Now.AddDays(-7);

                if (File.Exists(_archivoSemanal))
                {
                    string json = File.ReadAllText(_archivoSemanal);
                    var guardadas = JsonSerializer.Deserialize<List<OrdenModel>>(json);
                    if (guardadas != null)
                        listaAcumulada.AddRange(guardadas);
                }

                // Migración única si quedó algún archivo del formato diario anterior
                if (Directory.Exists(carpetaDiariaVieja))
                {
                    foreach (string f in Directory.GetFiles(carpetaDiariaVieja, "ordenes_cerradas_*.json"))
                    {
                        try
                        {
                            var viejas = JsonSerializer.Deserialize<List<OrdenModel>>(File.ReadAllText(f));
                            if (viejas != null)
                            {
                                foreach (var v in viejas)
                                {
                                    v.FechaCierre ??= File.GetLastWriteTime(f);
                                    if (!listaAcumulada.Any(x => x.Id == v.Id))
                                        listaAcumulada.Add(v);
                                }
                            }
                            File.Delete(f);
                        }
                        catch { }
                    }
                }

                _historialSemanalCompleto = listaAcumulada
                    .Where(o => (o.FechaCierre ?? DateTime.Now) >= limite7Dias)
                    .OrderByDescending(o => o.FechaCierre ?? DateTime.MinValue)
                    .ToList();

                Guardar();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Historial Error] Al inicializar historial semanal: {ex.Message}");
            }

            return _historialSemanalCompleto.AsReadOnly();
        }

        public List<OrdenModel> ObtenerCerradasDeHoy()
        {
            return _historialSemanalCompleto
                .Where(o => (o.FechaCierre ?? DateTime.Now).Date == DateTime.Today)
                .ToList();
        }

        public void RegistrarOActualizarCierre(OrdenModel orden, DateTime momentoCierre)
        {
            if (orden == null || string.IsNullOrWhiteSpace(orden.Id)) return;

            orden.Descripcion = AgregarMarcaHoraCierre(orden.Descripcion, momentoCierre);
            orden.FechaCierre = momentoCierre;
            orden.TieneSeparadorAbiertas = false;
            orden.TieneSeparadorCategorias = false;

            _historialSemanalCompleto.RemoveAll(o => string.Equals(o.Id?.Trim(), orden.Id.Trim(), StringComparison.OrdinalIgnoreCase));
            _historialSemanalCompleto.Insert(0, orden);
            Guardar();
        }

        public List<OrdenModel> Buscar(string criterio)
        {
            if (string.IsNullOrWhiteSpace(criterio))
                return new List<OrdenModel>();

            string q = criterio.Trim();

            return _historialSemanalCompleto
                .Where(o =>
                    (!string.IsNullOrEmpty(o.Id) && o.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(o.Etiqueta) && o.Etiqueta.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) ||
                    (!string.IsNullOrEmpty(o.Descripcion) && o.Descripcion.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0))
                .ToList();
        }

        public static string AgregarMarcaHoraCierre(string descripcion, DateTime momentoCierre)
        {
            string descBase = string.IsNullOrWhiteSpace(descripcion) ? "Orden Cerrada" : descripcion.Trim();
            string sello = momentoCierre.ToString("HH:mm:ss dd/MM/yyyy");
            descBase = RegexMarcaCierre.Replace(descBase, "").Trim();
            return $"{descBase} [{sello}]";
        }

        private void Guardar()
        {
            try
            {
                if (!Directory.Exists(_carpetaHistorial))
                    Directory.CreateDirectory(_carpetaHistorial);

                string json = JsonSerializer.Serialize(_historialSemanalCompleto, OpcionesJson);
                File.WriteAllText(_archivoSemanal, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Historial Error] Al guardar órdenes cerradas: {ex.Message}");
            }
        }
    }
}