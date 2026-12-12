using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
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
        private bool _tieneSeparadorAbiertas = false;
        private bool _tieneSeparadorCategorias = false;
        private DateTime? _fechaCierre;

        public string Id
        {
            get => _id;
            set
            {
                _id = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TextoCompleto));
                OnPropertyChanged(nameof(LineaPrincipal));
                OnPropertyChanged(nameof(LineaSecundaria));
            }
        }

        public string Etiqueta
        {
            get => _etiqueta;
            set
            {
                _etiqueta = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TextoCompleto));
                OnPropertyChanged(nameof(LineaPrincipal));
                OnPropertyChanged(nameof(LineaSecundaria));
                OnPropertyChanged(nameof(EsSinEtiqueta));
                OnPropertyChanged(nameof(ColorEstadoFechaHex));
            }
        }

        public string Descripcion
        {
            get => _descripcion;
            set
            {
                _descripcion = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(TextoCompleto));
                OnPropertyChanged(nameof(LineaPrincipal));
                OnPropertyChanged(nameof(LineaSecundaria));
                OnPropertyChanged(nameof(ColorEstadoFechaHex));
            }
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

        public DateTime? FechaCierre
        {
            get => _fechaCierre;
            set
            {
                if (_fechaCierre != value)
                {
                    _fechaCierre = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool TieneSeparadorAbiertas
        {
            get => _tieneSeparadorAbiertas;
            set { if (_tieneSeparadorAbiertas != value) { _tieneSeparadorAbiertas = value; OnPropertyChanged(); } }
        }

        public bool TieneSeparadorCategorias
        {
            get => _tieneSeparadorCategorias;
            set { if (_tieneSeparadorCategorias != value) { _tieneSeparadorCategorias = value; OnPropertyChanged(); } }
        }

        public bool TieneZona => !string.IsNullOrWhiteSpace(Zona);

        public bool EsSinEtiqueta =>
            !string.IsNullOrWhiteSpace(Etiqueta) &&
            Etiqueta.Trim().Equals("Sin Etiqueta", StringComparison.OrdinalIgnoreCase);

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

        public string ColorEstadoFechaHex
        {
            get
            {
                if (EsSinEtiqueta)
                    return "#FACC15"; // Amarillo cuando dice "Sin Etiqueta"

                if (string.IsNullOrWhiteSpace(Descripcion))
                    return "Transparent";

                var match = Regex.Match(Descripcion, @"\[(\d{2})/(\d{2})\]");
                if (!match.Success)
                {
                    // Si ya terminó de cargar, tiene etiqueta real, pero la etiqueta no tiene fecha -> Morado
                    bool estaCargando =
                        (!string.IsNullOrWhiteSpace(Etiqueta) && Etiqueta.Trim().Equals("Cargando...", StringComparison.OrdinalIgnoreCase)) ||
                        Descripcion.Trim().StartsWith("Cargando", StringComparison.OrdinalIgnoreCase);

                    if (!estaCargando && !string.IsNullOrWhiteSpace(Etiqueta))
                        return "#9569fa"; // Morado (con etiqueta, sin fecha)

                    return "Transparent";
                }

                if (int.TryParse(match.Groups[1].Value, out int dia) &&
                    int.TryParse(match.Groups[2].Value, out int mes))
                {
                    DateTime hoy = DateTime.Today;
                    int anio = hoy.Year;

                    if (hoy.Month == 12 && mes == 1) anio++;
                    else if (hoy.Month == 1 && mes == 12) anio--;

                    try
                    {
                        DateTime fechaEtiqueta = new DateTime(anio, mes, dia);

                        if (fechaEtiqueta == hoy)
                            return "#FDBA74"; // Naranja suave (hoy)
                        else if (fechaEtiqueta > hoy)
                            return "#22C55E"; // Verde (fecha posterior)
                        else
                            return "#EF4444"; // Rojo (fecha anterior)
                    }
                    catch
                    {
                        return "Transparent";
                    }
                }

                return "Transparent";
            }
        }

        public string LineaPrincipal
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Descripcion))
                    return string.IsNullOrWhiteSpace(Etiqueta) ? Id : $"{Id} - {Etiqueta}";

                string desc = Descripcion.Trim();
                int idxCorte = desc.IndexOfAny(new[] { '[', '(' });
                return idxCorte > 0 ? desc.Substring(0, idxCorte).Trim() : desc;
            }
        }

        public string LineaSecundaria
        {
            get
            {
                string etiquetaTexto = !string.IsNullOrWhiteSpace(Etiqueta) ? Etiqueta : "Sin Etiqueta";

                if (string.IsNullOrWhiteSpace(Descripcion))
                    return $"#{Id}  •  {etiquetaTexto}";

                string desc = Descripcion.Trim();
                int idxCorte = desc.IndexOfAny(new[] { '[', '(' });
                string metadatos = idxCorte > 0 ? desc.Substring(idxCorte).Trim() : "";

                return string.IsNullOrEmpty(metadatos)
                    ? $"#{Id}  •  {etiquetaTexto}"
                    : $"#{Id}  •  {etiquetaTexto}  •  {metadatos}";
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