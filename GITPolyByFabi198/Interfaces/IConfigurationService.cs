using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IConfigurationService
    {
        ConfigurationModel CargarConfiguracion();
        void GuardarConfiguracion(ConfigurationModel config);
        List<CategoriaRegla> CargarReglasCategorias();
        void GuardarReglasCategorias(List<CategoriaRegla> reglas);
        List<CategoriaRegla> ObtenerReglasPorDefecto();
    }
}
