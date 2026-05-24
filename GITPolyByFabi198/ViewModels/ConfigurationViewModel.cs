using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using Google.Apis.Sheets.v4.Data;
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

        [ObservableProperty]
        private string urlPlanilla = string.Empty;

        [ObservableProperty]
        private string spreadSheetId = string.Empty;
        

        public ICommand GuardarCommand { get; }

        public ConfigurationViewModel()
        {
            _configService = new ConfigurationService();
            // Levantamos los valores actuales al iniciar la pantalla
            var configActual = _configService.CargarConfiguracion();
            urlPlanilla = configActual.UrlPlanilla;
            spreadSheetId = configActual.SpreadSheetId;

            GuardarCommand = new RelayCommand(EjecutarGuardado);

        }

        partial void OnUrlPlanillaChanged(string value)
        {
            // Si el campo está vacío, limpiamos el ID
            if (string.IsNullOrWhiteSpace(value))
            {
                spreadSheetId = string.Empty;
                return;
            }

            // Si detecta el patrón de Google Sheets, extrae el ID al vuelo
            if (value.Contains("/d/"))
            {
                try
                {
                    int inicio = value.IndexOf("/d/") + 3;
                    int fin = value.IndexOf("/", inicio);
                    if (fin == -1) fin = value.Length;

                    // Asignamos la propiedad pública. Al cambiar, actualiza el XAML al instante
                    spreadSheetId = value.Substring(inicio, fin - inicio);
                }
                catch
                {
                    spreadSheetId = "URL Inválida o Malformada";
                }
            }
            else
            {
                // Si el operario pega directamente el ID limpio sin la URL
                spreadSheetId = value.Trim();
            }
        }

        private void EjecutarGuardado()
        {
            try
            {
                var nuevaConfig = new ConfigurationModel
                {
                    UrlPlanilla = this.urlPlanilla?.Trim()
                };

                _configService.GuardarConfiguracion(nuevaConfig);

                // Actualizamos el ID visual en la pantalla después del cálculo automático
                spreadSheetId = _configService.CargarConfiguracion().SpreadSheetId;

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
