using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.Views;
using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace GITPolyByFabi198
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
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

        private async void BtnPerfil_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button boton && boton.Tag is ProfileModel perfilSeleccionado)
            {

                try
                {
                    string usuario = perfilSeleccionado.Username;
                    string password = perfilSeleccionado.Password;

                    // Ejecuta el login apuntando a /login y chequea la cookie de sesión
                    bool loginExitoso = await _authService.LoginAsync(usuario, password);

                    if (loginExitoso)
                    {

                        App.PerfilActivo = perfilSeleccionado;

                        // Si tiene la cookie session_id, abre Orders y destruye el Login
                        Orders ventanaOrders = new Orders();
                        ventanaOrders.Show();
                        this.Close();
                    }
                    else
                    {
                        MessageBox.Show("No se pudo comprobar la cookie de sesión (session_id).", "Error de Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }

                }
                catch (Exception ex)
                {

                    MessageBox.Show($"Error al iniciar sesión: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);

                }

                this.Close();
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

            ContenedorPerfiles.Visibility = Visibility.Collapsed;

            ContenedorVistas.Content = new GITPolyByFabi198.Views.Configuration();
            ContenedorVistas.Visibility = Visibility.Visible;


            /*
            GridPrincipal.Children.Clear();
            GridPrincipal.Children.Add(new GITPolyByFabi198.Views.Configuration());
            */
        }

        public void VolverAlMenuPrincipal()
        {
            ContenedorVistas.Content = null;
            ContenedorVistas.Visibility = Visibility.Collapsed;

            
            ContenedorPerfiles.Visibility = Visibility.Visible;
        }
    }
}