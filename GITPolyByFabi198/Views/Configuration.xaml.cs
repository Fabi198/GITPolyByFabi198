using GITPolyByFabi198.ViewModels;
using System;
using System.Collections.Generic;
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
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace GITPolyByFabi198.Views
{
    
    public partial class Configuration : UserControl
    {

        private ConfigurationViewModel _viewModel => (ConfigurationViewModel)this.DataContext;

        public Configuration()
        {
            InitializeComponent();

            this.DataContext = new ConfigurationViewModel();
            _viewModel.OnGuardadoExitoso += ConfigurationViewModel_OnGuardadoExitoso;
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            // Cambiamos el cursor a espera para dar feedback visual, igual que hacés en Orders
            this.Cursor = System.Windows.Input.Cursors.Wait;

            try
            {
                // Como "EjecutarGuardado" es privado en tu ViewModel pero "GuardarCommand" es público,
                // la forma correcta y limpia de ejecutarlo desde C# es llamando al Execute del comando:
                if (_viewModel.GuardarCommand != null && _viewModel.GuardarCommand.CanExecute(null))
                {
                    _viewModel.GuardarCommand.Execute(null);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al procesar la acción: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                // Restablecemos el cursor
                this.Cursor = System.Windows.Input.Cursors.Arrow;
            }
        }

        private void BtnVolver_Click(object sender, RoutedEventArgs e)
        {
            var mainWindow = Window.GetWindow(this) as MainWindow;

            if (mainWindow != null)
            {
                mainWindow.VolverAlMenuPrincipal();
            }
        }

        private void ResetearCamposManual()
        {
            // Podés acceder y modificar las propiedades que generó el CommunityToolkit [ObservableProperty]
            _viewModel.UrlPlanilla = string.Empty;
            _viewModel.SpreadSheetId = string.Empty;
        }

        private void FiltroTexto_TextChanged(object sender, TextChangedEventArgs e)
        {
            _viewModel?.ActualizarSimulador();
        }

        private void ConfigurationViewModel_OnGuardadoExitoso()
        {
            // Buscamos la ventana principal que tiene el "GridPrincipal"
            var mainWindow = Window.GetWindow(this) as MainWindow; // Asegurate de que se llame MainWindow
            if (mainWindow != null)
            {
                // Ejecutamos el método que limpia la pantalla y vuelve a mostrar el inicio
                mainWindow.VolverAlMenuPrincipal();
            }
        }

    }
}
