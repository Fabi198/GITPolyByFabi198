using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IWeeklyHistoryRepository
    {
        IReadOnlyList<OrdenModel> InicializarYCargar();
        List<OrdenModel> ObtenerCerradasDeHoy();
        void RegistrarOActualizarCierre(OrdenModel orden, DateTime momentoCierre);
        List<OrdenModel> Buscar(string criterio);
    }
}
