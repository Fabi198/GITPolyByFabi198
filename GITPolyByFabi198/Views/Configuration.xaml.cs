using GITPolyByFabi198.ViewModels;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GITPolyByFabi198.Views
{
    public partial class Configuration : UserControl
    {
        private ConfigurationViewModel ViewModel => DataContext as ConfigurationViewModel;

        public Configuration()
    : this(App.Services.CreateConfigurationViewModel())
        {
        }

        public Configuration(ConfigurationViewModel viewModel)
        {
            InitializeComponent();

            DataContext = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
            viewModel.OnGuardadoExitoso += ConfigurationViewModel_OnGuardadoExitoso;
            Unloaded += Configuration_Unloaded;
        }

        private void Configuration_Unloaded(object sender, RoutedEventArgs e)
        {
            if (ViewModel != null)
            {
                ViewModel.OnGuardadoExitoso -= ConfigurationViewModel_OnGuardadoExitoso;
            }
            Unloaded -= Configuration_Unloaded;
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            Cursor = Cursors.Wait;

            try
            {
                if (ViewModel?.GuardarCommand != null && ViewModel.GuardarCommand.CanExecute(null))
                {
                    ViewModel.GuardarCommand.Execute(null);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al procesar la acción: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                Cursor = Cursors.Arrow;
            }
        }

        private void BtnVolver_Click(object sender, RoutedEventArgs e)
        {
            NavegarAlMenuPrincipal();
        }

        private void FiltroTexto_TextChanged(object sender, TextChangedEventArgs e)
        {
            ViewModel?.ActualizarSimulador();
        }

        private void ConfigurationViewModel_OnGuardadoExitoso()
        {
            NavegarAlMenuPrincipal();
        }

        private void NavegarAlMenuPrincipal()
        {
            if (Window.GetWindow(this) is MainWindow mainWindow)
            {
                mainWindow.VolverAlMenuPrincipal();
            }
        }
    }
}