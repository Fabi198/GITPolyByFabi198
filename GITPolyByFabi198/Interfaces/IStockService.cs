using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IStockService
    {
        Task<StockPrincipalResult> ConsultarStockPrincipalAsync(string articuloId);
    }
}
