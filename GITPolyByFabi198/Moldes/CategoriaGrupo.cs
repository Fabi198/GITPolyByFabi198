using System.Collections.ObjectModel;

namespace GITPolyByFabi198.Moldes
{
    public class CategoriaGrupo
    {
        public string Clave { get; set; } = "";
        public string NombreMostrar { get; set; } = "";
        public ObservableCollection<OrdenModel> Ordenes { get; set; } = new();
    }
}