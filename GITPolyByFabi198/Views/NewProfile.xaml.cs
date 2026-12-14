using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GITPolyByFabi198.Views
{
    public partial class NewProfile : Window
    {
        private readonly IAuthService _authService;
        private readonly IProfileService _profileService;

        public NewProfile()
    : this(App.Services.Auth, App.Services.Profile)
        {
        }

        public NewProfile(IAuthService authService, IProfileService profileService)
        {
            InitializeComponent();

            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        }

        private async void BtnIngresar_Click(object sender, RoutedEventArgs e)
        {
            string nombre = txtName.Text?.Trim();
            string usuario = txtUsuario.Text?.Trim();
            string password = txtPassword.Password;

            if (string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Completá Nombre, Usuario y Contraseña antes de continuar.",
                                "Campos requeridos", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var boton = sender as Button;
            if (boton != null) boton.IsEnabled = false;
            Cursor = Cursors.Wait;

            try
            {
                _authService.ResetSession();
                bool loginExitoso = await _authService.LoginAsync(usuario, password);

                if (loginExitoso)
                {
                    string rutaAvatarInterna = _profileService.OptimizarYGuardarAvatar(txtAvatarPath.Text, usuario);

                    var nuevoPerfil = new ProfileModel
                    {
                        Nombre = nombre,
                        Username = usuario,
                        Password = password,
                        AvatarUrl = rutaAvatarInterna,
                        EsBetaTester = chkBetaTester.IsChecked == true
                    };

                    var perfiles = _profileService.CargarPerfiles() ?? new List<ProfileModel>();

                    // Si ya existía un perfil con el mismo usuario, lo reemplazamos para evitar duplicados
                    perfiles.RemoveAll(p => string.Equals(p.Username?.Trim(), usuario, StringComparison.OrdinalIgnoreCase));
                    perfiles.Add(nuevoPerfil);

                    _profileService.GuardarPerfiles(perfiles);
                    App.PerfilActivo = nuevoPerfil;

                    var mainWindow = new MainWindow();
                    mainWindow.Show();
                    Close();
                }
                else
                {
                    MessageBox.Show("No se pudo comprobar la cookie de sesión (session_id).",
                                    "Error de Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al iniciar sesión: {ex.Message}",
                                "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                if (boton != null) boton.IsEnabled = true;
                Cursor = Cursors.Arrow;
            }
        }

        private void BtnBuscarAvatar_Click(object sender, RoutedEventArgs e)
        {
            var openFileDialog = new OpenFileDialog
            {
                Filter = "Imágenes (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png|Todos los archivos (*.*)|*.*",
                Title = "Seleccionar Foto de Perfil"
            };

            if (openFileDialog.ShowDialog() == true)
            {
                txtAvatarPath.Text = openFileDialog.FileName;
            }
        }
    }
}