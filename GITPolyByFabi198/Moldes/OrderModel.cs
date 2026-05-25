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
    }
}
