using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;

namespace GITPolyByFabi198.Moldes
{
    public class CategoriaGrupo : INotifyPropertyChanged
    {
        private ObservableCollection<OrdenModel> _ordenes;

        public string Clave { get; set; } = "";
        public string NombreMostrar { get; set; } = "";

        public ObservableCollection<OrdenModel> Ordenes
        {
            get => _ordenes;
            set
            {
                if (_ordenes != null)
                {
                    _ordenes.CollectionChanged -= Ordenes_CollectionChanged;
                    foreach (var o in _ordenes)
                        o.PropertyChanged -= Orden_PropertyChanged;
                }

                _ordenes = value;

                if (_ordenes != null)
                {
                    _ordenes.CollectionChanged += Ordenes_CollectionChanged;
                    foreach (var o in _ordenes)
                        o.PropertyChanged += Orden_PropertyChanged;
                }

                OnPropertyChanged();
                OnPropertyChanged(nameof(ColorBadgeHex));
                OnPropertyChanged(nameof(ColorTextoBadgeHex));
            }
        }

        public CategoriaGrupo()
        {
            Ordenes = new ObservableCollection<OrdenModel>();
        }

        private void Ordenes_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
            {
                foreach (OrdenModel o in e.OldItems)
                    o.PropertyChanged -= Orden_PropertyChanged;
            }

            if (e.NewItems != null)
            {
                foreach (OrdenModel o in e.NewItems)
                    o.PropertyChanged += Orden_PropertyChanged;
            }

            OnPropertyChanged(nameof(ColorBadgeHex));
            OnPropertyChanged(nameof(ColorTextoBadgeHex));
        }

        private void Orden_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(OrdenModel.ColorEstadoFechaHex) ||
                e.PropertyName == nameof(OrdenModel.EsSinEtiqueta) ||
                e.PropertyName == nameof(OrdenModel.Descripcion) ||
                e.PropertyName == nameof(OrdenModel.Etiqueta))
            {
                OnPropertyChanged(nameof(ColorBadgeHex));
                OnPropertyChanged(nameof(ColorTextoBadgeHex));
            }
        }

        public string ColorBadgeHex
        {
            get
            {
                if (Ordenes == null || Ordenes.Count == 0)
                    return "#475569";

                // 1. Naranja (al menos una orden con fecha de hoy)
                if (Ordenes.Any(o => o.ColorEstadoFechaHex.Equals("#FDBA74", StringComparison.OrdinalIgnoreCase)))
                    return "#F97316";

                // 2. Verde (al menos una orden con fecha futura)
                if (Ordenes.Any(o => o.ColorEstadoFechaHex.Equals("#22C55E", StringComparison.OrdinalIgnoreCase)))
                    return "#16A34A";

                // 3. Rojo (al menos una orden con fecha pasada)
                if (Ordenes.Any(o => o.ColorEstadoFechaHex.Equals("#EF4444", StringComparison.OrdinalIgnoreCase)))
                    return "#DC2626";

                // 4. Morado (solo quedan órdenes con etiqueta, pero sin fecha)
                if (Ordenes.Any(o => o.ColorEstadoFechaHex.Equals("#9569fa", StringComparison.OrdinalIgnoreCase)))
                    return "#9569fa";

                // 5. Amarillo (solo quedan órdenes Sin Etiqueta / amarillas)
                if (Ordenes.Any(o => o.EsSinEtiqueta || o.ColorEstadoFechaHex.Equals("#FACC15", StringComparison.OrdinalIgnoreCase)))
                    return "#FACC15";

                return "#475569";
            }
        }

        public string ColorTextoBadgeHex =>
            ColorBadgeHex.Equals("#FACC15", StringComparison.OrdinalIgnoreCase) ? "#1E293B" : "#FFFFFF";

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}