using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace GITPolyByFabi198.Views
{
    /// <summary>
    /// Lógica de interacción para NewProfile.xaml
    /// </summary>
    public partial class NewProfile : Window
    {

        private readonly AuthService _authService = AuthService.Instance;
        public ObservableCollection<ProfileModel> Perfiles { get; set; }

        public NewProfile()
        {
            InitializeComponent();
        }

        private async void BtnIngresar_Click(object sender, RoutedEventArgs e)
        {

            var boton = (Button)sender;
            boton.IsEnabled = false;


            try
            {
                string usuario = txtUsuario.Text;
                string password = txtPassword.Password;

                // Ejecuta el login apuntando a /login y chequea la cookie de sesión
                bool loginExitoso = await _authService.LoginAsync(usuario, password);

                if (loginExitoso)
                {

                    string rutaAvatarInterna = ProfileService.OptimizarYGuardarAvatar(txtAvatarPath.Text, txtUsuario.Text);

                    var nuevoPerfil = new ProfileModel
                    {
                        Nombre = txtName.Text,
                        Username = txtUsuario.Text,
                        Password = txtPassword.Password,
                        AvatarUrl = rutaAvatarInterna
                    };

                    // 1. CONTROL DE SEGURIDAD: Si Perfiles es null, creamos una lista limpia o la cargamos del disco
                    if (Perfiles == null)
                    {
                        // Intentamos levantar los perfiles existentes para no pisar los de los demás operadores
                        var existentes = ProfileService.CargarPerfiles() ?? new List<ProfileModel>();
                        Perfiles = new ObservableCollection<ProfileModel>(existentes);
                    }

                    // 2. ¡CLAVE!: Sumamos el nuevo perfil que se acaba de loguear con éxito
                    Perfiles.Add(nuevoPerfil);

                    // 3. Persistimos la lista completa (incluyendo al nuevo usuario) en el JSON
                    ProfileService.GuardarPerfiles(Perfiles.ToList());

                    App.PerfilActivo = nuevoPerfil;

                    // 4. Continuamos al flujo principal
                    MainWindow mainWindow = new MainWindow();
                    mainWindow.Show();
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

        private void BtnBuscarAvatar_Click(object sender, RoutedEventArgs e)
        {
            // Creamos el selector de archivos nativo de Windows
            OpenFileDialog openFileDialog = new OpenFileDialog();

            // Filtramos para que solo deje elegir formatos de imagen comunes
            openFileDialog.Filter = "Imágenes (*.jpg;*.jpeg;*.png)|*.jpg;*.jpeg;*.png|Todos los archivos (*.*)|*.*";
            openFileDialog.Title = "Seleccionar Foto de Perfil";

            // Si el usuario selecciona un archivo y le da a "Abrir"
            if (openFileDialog.ShowDialog() == true)
            {
                // Clavamos la ruta absoluta (.txtAvatarPath.Text) adentro del cuadro de texto
                txtAvatarPath.Text = openFileDialog.FileName;
            }
        }

    }
}
