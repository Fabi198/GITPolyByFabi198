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
        private readonly AuthService _authService = AuthService.Instance;
        public ObservableCollection<ProfileModel> Perfiles { get; set; }

        public MainWindow()
        {
            InitializeComponent();

            var perfilesGuardados = ProfileService.CargarPerfiles();
            Perfiles = new ObservableCollection<ProfileModel>(perfilesGuardados);
            ItemsPerfiles.ItemsSource = Perfiles;
        }

        private async void IniciarSesionConPerfil(ProfileModel perfilSeleccionado)
        {
            if (perfilSeleccionado == null) return;

            this.Cursor = Cursors.Wait;
            try
            {
                string usuario = perfilSeleccionado.Username;
                string password = perfilSeleccionado.Password;

                bool loginExitoso = await _authService.LoginAsync(usuario, password);

                if (loginExitoso)
                {
                    App.PerfilActivo = perfilSeleccionado;

                    Orders ventanaOrders = new Orders();
                    ventanaOrders.Show();
                    this.Close();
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
                this.Cursor = Cursors.Arrow;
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
                    ProfileService.EliminarPerfil(perfil);
                    Perfiles.Remove(perfil);
                }
            }
        }

        private void BtnAnadirPerfil_Click(object sender, RoutedEventArgs e)
        {
            NewProfile ventanaNewProfile = new NewProfile();
            ventanaNewProfile.Show();
            this.Close();
        }

        public void BtnAjustesGlobal_Click(object sender, RoutedEventArgs e)
        {
            this.Width = 980;
            this.Height = 680;

            ContenedorPerfiles.Visibility = Visibility.Collapsed;
            ContenedorVistas.Content = new GITPolyByFabi198.Views.Configuration();
            ContenedorVistas.Visibility = Visibility.Visible;
        }

        public void VolverAlMenuPrincipal()
        {
            this.Width = 800;
            this.Height = 450;

            ContenedorVistas.Content = null;
            ContenedorVistas.Visibility = Visibility.Collapsed;
            ContenedorPerfiles.Visibility = Visibility.Visible;
        }
    }
}