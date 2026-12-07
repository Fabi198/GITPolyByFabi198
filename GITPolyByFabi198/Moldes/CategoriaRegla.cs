using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace GITPolyByFabi198.Moldes
{
    public class CategoriaRegla : INotifyPropertyChanged
    {
        public string Clave { get; set; } = "";

        private string _nombreMostrar = "";
        public string NombreMostrar
        {
            get => _nombreMostrar;
            set
            {
                if (_nombreMostrar != value)
                {
                    _nombreMostrar = value;
                    OnPropertyChanged();
                }
            }
        }

        private int _prioridad;
        public int Prioridad
        {
            get => _prioridad;
            set
            {
                if (_prioridad != value)
                {
                    _prioridad = value;
                    OnPropertyChanged();
                }
            }
        }

        private string _incluirTexto = "";
        private string _excluirTexto = "";
        private string _excepcionesTexto = "";

        [JsonIgnore]
        public string IncluirTexto
        {
            get => _incluirTexto;
            set
            {
                if (_incluirTexto != value)
                {
                    _incluirTexto = value;
                    OnPropertyChanged();
                }
            }
        }

        [JsonIgnore]
        public string ExcluirTexto
        {
            get => _excluirTexto;
            set
            {
                if (_excluirTexto != value)
                {
                    _excluirTexto = value;
                    OnPropertyChanged();
                }
            }
        }

        [JsonIgnore]
        public string ExcepcionesTexto
        {
            get => _excepcionesTexto;
            set
            {
                if (_excepcionesTexto != value)
                {
                    _excepcionesTexto = value;
                    OnPropertyChanged();
                }
            }
        }

        public List<string> Incluir
        {
            get => ParsearLista(_incluirTexto);
            set => IncluirTexto = value != null ? string.Join(", ", value) : "";
        }

        public List<string> Excluir
        {
            get => ParsearLista(_excluirTexto);
            set => ExcluirTexto = value != null ? string.Join(", ", value) : "";
        }

        public List<string> ExcepcionesExclusion
        {
            get => ParsearLista(_excepcionesTexto);
            set => ExcepcionesTexto = value != null ? string.Join(", ", value) : "";
        }

        private static List<string> ParsearLista(string texto)
        {
            if (string.IsNullOrWhiteSpace(texto))
                return new List<string>();

            return texto.Split(',')
                        .Select(item => item.Trim())
                        .Where(limpio => !string.IsNullOrEmpty(limpio))
                        .ToList();
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}