using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IThemeService : INotifyPropertyChanged
    {
        bool EsModoOscuro { get; set; }
        event Action<bool> TemaCambiado;
        void InicializarDesdeConfig();
    }
}
