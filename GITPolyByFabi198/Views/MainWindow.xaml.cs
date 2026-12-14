using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.Views;
using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GITPolyByFabi198
{
    public partial class MainWindow : Window
    {
        private readonly IAuthService _authService;
        private readonly IProfileService _profileService;

        public ObservableCollection<ProfileModel> Perfiles { get; set; }

        public MainWindow()
    : this(App.Services.Auth, App.Services.Profile)
        {
        }

        public MainWindow(IAuthService authService, IProfileService profileService)
        {
            InitializeComponent();

            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));

            CargarPerfilesGuardados();
        }

        private void CargarPerfilesGuardados()
        {
            var perfilesGuardados = _profileService.CargarPerfiles();
            Perfiles = new ObservableCollection<ProfileModel>(perfilesGuardados);
            ItemsPerfiles.ItemsSource = Perfiles;
        }

        private async void IniciarSesionConPerfil(ProfileModel perfilSeleccionado)
        {
            if (perfilSeleccionado == null) return;

            Cursor = Cursors.Wait;
            try
            {
                _authService.ResetSession();
                bool loginExitoso = await _authService.LoginAsync(perfilSeleccionado.Username, perfilSeleccionado.Password);

                if (loginExitoso)
                {
                    App.PerfilActivo = perfilSeleccionado;

                    var ventanaOrders = new Orders();
                    ventanaOrders.Show();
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
                Cursor = Cursors.Arrow;
            }
        }

        private void CardPerfil_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (sender is FrameworkElement elem && elem.Tag is ProfileModel perfilSeleccionado)
            {
                IniciarSesionConPerfil(perfilSeleccionado);
            }
        }

        private void BtnEliminarPerfil_Click(object sender, RoutedEventArgs e)
        {
            e.Handled = true;

            if (sender is Button btn && btn.Tag is ProfileModel perfil)
            {
                var confirm = MessageBox.Show(
                    $"¿Seguro que querés eliminar el perfil '{perfil.Nombre}'?",
                    "Eliminar Perfil",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (confirm == MessageBoxResult.Yes)
                {
                    _profileService.EliminarPerfil(perfil);
                    Perfiles.Remove(perfil);
                }
            }
        }

        private void BtnAnadirPerfil_Click(object sender, RoutedEventArgs e)
        {
            var ventanaNewProfile = new NewProfile();
            ventanaNewProfile.Show();
            Close();
        }

        public void BtnAjustesGlobal_Click(object sender, RoutedEventArgs e)
        {
            Width = 980;
            Height = 680;
            CentrarVentanaEnPantalla();

            ContenedorPerfiles.Visibility = Visibility.Collapsed;
            ContenedorVistas.Content = new Configuration();
            ContenedorVistas.Visibility = Visibility.Visible;
        }

        public void VolverAlMenuPrincipal()
        {
            Width = 800;
            Height = 450;
            CentrarVentanaEnPantalla();

            ContenedorVistas.Content = null;
            ContenedorVistas.Visibility = Visibility.Collapsed;
            ContenedorPerfiles.Visibility = Visibility.Visible;
        }

        private void CentrarVentanaEnPantalla()
        {
            Left = (SystemParameters.WorkArea.Width - Width) / 2 + SystemParameters.WorkArea.Left;
            Top = (SystemParameters.WorkArea.Height - Height) / 2 + SystemParameters.WorkArea.Top;
        }
    }
}