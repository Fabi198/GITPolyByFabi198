using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GITPolyByFabi198.Services.ProfileServices
{
    public class ProfileService : IProfileService
    {
        private static readonly string RutaArchivo = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GITPolyByFabi198", "perfiles.json");

        private readonly IAvatarProcessor _avatarProcessor;

        public ProfileService() : this(new AvatarProcessor()) { }

        public ProfileService(IAvatarProcessor avatarProcessor)
        {
            _avatarProcessor = avatarProcessor ?? throw new ArgumentNullException(nameof(avatarProcessor));
        }

        public List<ProfileModel> CargarPerfiles()
        {
            try
            {
                if (!File.Exists(RutaArchivo))
                    return new List<ProfileModel>();

                string json = File.ReadAllText(RutaArchivo);
                return JsonSerializer.Deserialize<List<ProfileModel>>(json) ?? new List<ProfileModel>();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al cargar perfiles: {ex.Message}");
                return new List<ProfileModel>();
            }
        }

        public void GuardarPerfiles(List<ProfileModel> perfiles)
        {
            try
            {
                string carpeta = Path.GetDirectoryName(RutaArchivo);
                if (!Directory.Exists(carpeta))
                    Directory.CreateDirectory(carpeta);

                string json = JsonSerializer.Serialize(perfiles);
                File.WriteAllText(RutaArchivo, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al guardar perfiles: {ex.Message}");
            }
        }

        public string OptimizarYGuardarAvatar(string rutaOriginal, string username)
            => _avatarProcessor.OptimizarYGuardarAvatar(rutaOriginal, username);

        public void EliminarPerfil(ProfileModel perfilAEliminar)
        {
            if (perfilAEliminar == null) return;

            try
            {
                var perfiles = CargarPerfiles();

                var encontrado = perfiles.FirstOrDefault(p =>
                    (!string.IsNullOrWhiteSpace(perfilAEliminar.Username) &&
                     string.Equals(p.Username, perfilAEliminar.Username, StringComparison.OrdinalIgnoreCase)) ||
                    (string.IsNullOrWhiteSpace(perfilAEliminar.Username) &&
                     string.Equals(p.Nombre, perfilAEliminar.Nombre, StringComparison.OrdinalIgnoreCase)));

                if (encontrado != null)
                {
                    perfiles.Remove(encontrado);
                    GuardarPerfiles(perfiles);

                    bool avatarEnUsoPorOtro = perfiles.Any(p =>
                        string.Equals(p.AvatarUrl, encontrado.AvatarUrl, StringComparison.OrdinalIgnoreCase));

                    if (!avatarEnUsoPorOtro)
                    {
                        _avatarProcessor.EliminarAvatarSiExiste(encontrado.AvatarUrl);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al eliminar perfil: {ex.Message}");
            }
        }
    }
}