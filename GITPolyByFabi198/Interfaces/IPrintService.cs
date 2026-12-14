using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IPrintService
    {
        bool DebeRecortarEtiqueta();
        void ImprimirEtiquetaSilenciosa(string rutaPdf);
    }
}
