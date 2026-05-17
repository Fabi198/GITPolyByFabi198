using GITPolyByFabi198.Services;
using GITPolyByFabi198.Views;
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

        public MainWindow()
        {
            InitializeComponent();
        }

        private async void BtnIngresar_Click(object sender, RoutedEventArgs e)
        {
            
            var boton = (Button)sender;
            boton.IsEnabled = false;

            AuthService authService = new AuthService();

            try
            {
                string usuario = txtUsuario.Text;
                string password = txtPassword.Password;

                // Ejecuta el login apuntando a /login y chequea la cookie de sesión
                bool loginExitoso = await authService.LoginAsync(usuario, password);

                if (loginExitoso)
                {
                    // Si tiene la cookie session_id, abre Orders y destruye el Login
                    Orders ventanaOrders = new Orders(authService);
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
            finally
            {
                boton.IsEnabled = true;
            }
        }
    }
}