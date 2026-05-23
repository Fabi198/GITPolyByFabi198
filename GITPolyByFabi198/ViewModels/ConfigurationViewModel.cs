using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace GITPolyByFabi198.ViewModels
{
    partial class ConfigurationViewModel : ObservableObject
    {

        private readonly ConfigurationService _configService;
        private string _urlPlanilla;
        private string _spreadSheetId;

        public string UrlPlanilla
        {
            get => _urlPlanilla;
            set { _urlPlanilla = value; OnPropertyChanged(nameof(UrlPlanilla)); }
        }

        public string SpreadSheetId
        {
            get => _spreadSheetId;
            set { _spreadSheetId = value; OnPropertyChanged(nameof(SpreadSheetId)); }
        }

        public ICommand GuardarCommand { get; }

        public ConfigurationViewModel()
        {
            _configService = new ConfigurationService();
            // Levantamos los valores actuales al iniciar la pantalla
            var configActual = _configService.CargarConfiguracion();
            UrlPlanilla = configActual.UrlPlanilla;
            SpreadSheetId = configActual.SpreadSheetId;

            GuardarCommand = new RelayCommand(EjecutarGuardado);

        }

        private void EjecutarGuardado()
        {
            try
            {
                var nuevaConfig = new ConfigurationModel
                {
                    UrlPlanilla = this.UrlPlanilla?.Trim()
                };

                _configService.GuardarConfiguracion(nuevaConfig);

                // Actualizamos el ID visual en la pantalla después del cálculo automático
                SpreadSheetId = _configService.CargarConfiguracion().SpreadSheetId;

                MessageBox.Show("¡Ajustes guardados con éxito!\nReinicie la aplicación para aplicar los cambios en las listas de Flex.",
                                "Configuración", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error al guardar", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

    }
}
