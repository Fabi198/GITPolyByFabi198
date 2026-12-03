using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Moldes
{
    public class OrdenModel : INotifyPropertyChanged
    {
        private string _id = "";
        private string _etiqueta = "Cargando...";
        private string _descripcion = "Cargando artículo...";
        private string _tienda = "";
        private string _zona = "";

        public string Id
        {
            get => _id;
            set { _id = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextoCompleto)); }
        }

        public string Etiqueta
        {
            get => _etiqueta;
            set { _etiqueta = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextoCompleto)); }
        }

        public string Descripcion
        {
            get => _descripcion;
            set { _descripcion = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextoCompleto)); }
        }

        public string Tienda
        {
            get => _tienda;
            set { _tienda = value; OnPropertyChanged(); OnPropertyChanged(nameof(TextoCompleto)); }
        }

        public string Zona
        {
            get => _zona;
            set
            {
                _zona = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ZonaCorta));
                OnPropertyChanged(nameof(ColorZonaHex));
                OnPropertyChanged(nameof(ColorTextoZonaHex));
                OnPropertyChanged(nameof(TieneZona));
            }
        }

        public bool TieneZona => !string.IsNullOrWhiteSpace(Zona);

        public string ZonaCorta
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Zona)) return "";
                string z = Zona.Trim().ToUpper();
                if (z.Contains("CABA")) return "C";
                if (z.Contains("1")) return "1";
                if (z.Contains("2")) return "2";
                if (z.Contains("3")) return "3";
                if (z.Contains("4")) return "4";
                return z.Substring(0, 1);
            }
        }

        public string ColorZonaHex
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Zona)) return "Transparent";
                string z = Zona.Trim().ToUpper();
                if (z.Contains("CABA")) return "#FFFFFF"; // Blanco
                if (z.Contains("1")) return "#93C5FD";    // Celeste (Zona 1)
                if (z.Contains("2")) return "#6EE7B7";    // Verde (Zona 2)
                if (z.Contains("3")) return "#FCA5A5";    // Salmón / Rojo suave (Zona 3)
                if (z.Contains("4")) return "#2563EB";    // Azul fuerte (Zona 4 - Prioridad alta)
                return "#E5E7EB";
            }
        }

        public string ColorTextoZonaHex
        {
            get
            {
                if (!string.IsNullOrWhiteSpace(Zona) && Zona.Trim().ToUpper().Contains("4"))
                    return "#FFFFFF"; // Letra blanca sobre el azul oscuro de Zona 4
                return "#111827";     // Letra negra/oscura para el resto
            }
        }

        public string TextoCompleto => $"{Id} - {Etiqueta} - {Descripcion}";

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    public class OrderFlex
    {
        public string id { get; set; }
        public string tienda { get; set; }
        public string zona { get; set; }
    }
}