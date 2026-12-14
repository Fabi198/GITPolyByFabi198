using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IProfileService
    {
        List<ProfileModel> CargarPerfiles();
        void GuardarPerfiles(List<ProfileModel> perfiles);
        string OptimizarYGuardarAvatar(string rutaOriginal, string username);
        void EliminarPerfil(ProfileModel perfilAEliminar);
    }
}
