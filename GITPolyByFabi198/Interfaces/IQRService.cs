using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IQRService
    {
        Task<string> ExtraerTextoDelQrDesdeArchivoFisico(string rutaPdf);
        string ConvertirJsonAlFormatoPistola(string jsonCrudo);
    }
}
