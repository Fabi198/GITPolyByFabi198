using GITPolyByFabi198.Services.LabelServices;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace GITPolyByFabi198.Moldes
{
    public class OrdenDetails
    {
        public string Id { get; set; }
        public string UrlOrden { get; set; }
        public string Titulo { get; set; }
        public string Fecha { get; set; }
        public string Cliente { get; set; }
        public string Transporte { get; set; }
        public string Notas { get; set; }
        public string NotasInternas { get; set; }
        public string CodigoFabricante { get; set; }
        public LabelResult Etiqueta { get; set; }
        public string UrlAjaxCompleta { get; set; }
    }
}
