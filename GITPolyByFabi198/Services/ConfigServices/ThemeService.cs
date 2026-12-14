using GITPolyByFabi198.Interfaces;
using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;

namespace GITPolyByFabi198.Services.ConfigServices
{
    public class ThemeService : IThemeService
    {
        private static readonly Lazy<ThemeService> _instance = new(() => new ThemeService(new ConfigurationService()));
        public static ThemeService Instance => _instance.Value;

        private readonly IConfigurationService _configService;
        private bool _esModoOscuro;

        public bool EsModoOscuro
        {
            get => _esModoOscuro;
            set
            {
                if (_esModoOscuro != value)
                {
                    _esModoOscuro = value;
                    AplicarDiccionario(value);
                    GuardarPreferencia(value);
                    OnPropertyChanged();
                    TemaCambiado?.Invoke(value);
                }
            }
        }

        public event Action<bool> TemaCambiado;

        public ThemeService(IConfigurationService configService)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        }

        public void InicializarDesdeConfig()
        {
            var config = _configService.CargarConfiguracion();
            _esModoOscuro = config.EsModoOscuro;
            AplicarDiccionario(_esModoOscuro);
            OnPropertyChanged(nameof(EsModoOscuro));
        }

        private static void AplicarDiccionario(bool oscuro)
        {
            if (Application.Current == null) return;

            string rutaUri = oscuro
                ? "Themes/DarkTheme.xaml"
                : "Themes/LightTheme.xaml";

            var nuevoDiccionario = new ResourceDictionary
            {
                Source = new Uri(rutaUri, UriKind.Relative)
            };

            var diccionarios = Application.Current.Resources.MergedDictionaries;
            var existente = diccionarios.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.EndsWith("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.EndsWith("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)));

            if (existente != null)
                diccionarios.Remove(existente);

            diccionarios.Add(nuevoDiccionario);
        }

        private void GuardarPreferencia(bool oscuro)
        {
            try
            {
                var config = _configService.CargarConfiguracion();
                config.EsModoOscuro = oscuro;
                _configService.GuardarConfiguracion(config);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ThemeService] Error al guardar preferencia de tema: {ex.Message}");
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}