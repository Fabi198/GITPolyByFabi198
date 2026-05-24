using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using Google.Apis.Sheets.v4.Data;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace GITPolyByFabi198.ViewModels
{
    public partial class ConfigurationViewModel : ObservableObject
    {

        private readonly ConfigurationService _configService;
        private string _urlPlanilla;
        private string _spreadSheetId;

        [ObservableProperty]
        private string urlPlanilla = string.Empty;

        [ObservableProperty]
        private string spreadSheetId = string.Empty;

        [ObservableProperty]
        private ObservableCollection<string> listaImpresoras = new();

        [ObservableProperty]
        private string impresoraSeleccionada = string.Empty;


        public ICommand GuardarCommand { get; }

        public ConfigurationViewModel()
        {
            _configService = new ConfigurationService();
            var configActual = _configService.CargarConfiguracion();

            urlPlanilla = configActual.UrlPlanilla;
            spreadSheetId = configActual.SpreadSheetId;
            CargarImpresorasDelSistema();
            ImpresoraSeleccionada = configActual.ImpresoraEtiquetas;
            GuardarCommand = new RelayCommand(EjecutarGuardado);

        }

        private void CargarImpresorasDelSistema()
        {
            ListaImpresoras.Clear();
            foreach (string printer in PrinterSettings.InstalledPrinters)
            {
                ListaImpresoras.Add(printer);
            }
        }

        partial void OnUrlPlanillaChanged(string value)
        {
            // Si el campo está vacío, limpiamos el ID usando la propiedad pública
            if (string.IsNullOrWhiteSpace(value))
            {
                SpreadSheetId = string.Empty;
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

                    // 🎯 ASIGNAMOS A LA PROPIEDAD PÚBLICA (Con Mayúscula)
                    // Esto dispara el PropertyChanged automáticamente hacia el XAML
                    SpreadSheetId = value.Substring(inicio, fin - inicio);
                }
                catch
                {
                    SpreadSheetId = "URL Inválida o Malformada";
                }
            }
            else
            {
                // Si el operario pega directamente el ID limpio sin la URL
                SpreadSheetId = value.Trim();
            }
        }

        private void EjecutarGuardado()
        {
            try
            {
                var nuevaConfig = new ConfigurationModel
                {
                    UrlPlanilla = this.urlPlanilla?.Trim(),
                    SpreadSheetId = this.SpreadSheetId?.Trim(),
                    ImpresoraEtiquetas = this.ImpresoraSeleccionada
                };

                _configService.GuardarConfiguracion(nuevaConfig);

                // Actualizamos el ID visual en la pantalla después del cálculo automático
                SpreadSheetId = _configService.CargarConfiguracion().SpreadSheetId;

                MessageBox.Show("¡Ajustes guardados con éxito!",
                                "Configuración", MessageBoxButton.OK, MessageBoxImage.Information);
                OnGuardadoExitoso?.Invoke();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error al guardar", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }



        public delegate void GuardadoExitosoHandler();
        public event GuardadoExitosoHandler OnGuardadoExitoso;

    }
}
