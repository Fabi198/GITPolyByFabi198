using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.ConfigServices;
using GITPolyByFabi198.Services.GoogleServices;
using GITPolyByFabi198.Services.OrderServices;
using System;
using System.Collections.ObjectModel;
using System.Drawing.Printing;
using System.Linq;
using System.Windows;
using System.Windows.Input;

namespace GITPolyByFabi198.ViewModels
{
    public partial class ConfigurationViewModel : ObservableObject
    {
        private readonly IConfigurationService _configService;
        private readonly ICategoryClassifier _categoryClassifier;
        private readonly IThemeService _themeService;

        [ObservableProperty]
        private string urlPlanilla = string.Empty;

        [ObservableProperty]
        private string spreadSheetId = string.Empty;

        [ObservableProperty]
        private ObservableCollection<string> listaImpresoras = new();

        [ObservableProperty]
        private string impresoraSeleccionada = string.Empty;

        [ObservableProperty]
        private string enviaUsuario = string.Empty;

        [ObservableProperty]
        private string enviaContrasena = string.Empty;

        [ObservableProperty]
        private string enviaToken = string.Empty;

        [ObservableProperty]
        private ObservableCollection<CategoriaRegla> reglasCategorias = new();

        [ObservableProperty]
        private CategoriaRegla reglaSeleccionada;

        [ObservableProperty]
        private string textoPruebaArticulo = string.Empty;

        [ObservableProperty]
        private string resultadoPruebaCategoria = "Escribí o pegá el título de un artículo para probar...";

        public ICommand GuardarCommand { get; }
        public ICommand AplicarFiltrosCommand { get; }
        public ICommand AgregarCategoriaCommand { get; }
        public ICommand EliminarCategoriaCommand { get; }
        public ICommand SubirPrioridadCommand { get; }
        public ICommand BajarPrioridadCommand { get; }
        public ICommand RestaurarFiltrosCommand { get; }

        public ConfigurationViewModel()
            : this(new ConfigurationService(), new CategoryClassifier(), ThemeService.Instance)
        {
        }

        public ConfigurationViewModel(
            IConfigurationService configService,
            ICategoryClassifier categoryClassifier,
            IThemeService themeService)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _categoryClassifier = categoryClassifier ?? throw new ArgumentNullException(nameof(categoryClassifier));
            _themeService = themeService ?? throw new ArgumentNullException(nameof(themeService));

            var configActual = _configService.CargarConfiguracion();

            UrlPlanilla = configActual.UrlPlanilla;
            SpreadSheetId = configActual.SpreadSheetId;
            CargarImpresorasDelSistema();
            ImpresoraSeleccionada = configActual.ImpresoraEtiquetas;

            EnviaUsuario = configActual.EnviaUsuario;
            EnviaContrasena = configActual.EnviaContrasena;
            EnviaToken = configActual.EnviaToken;

            var reglas = _configService.CargarReglasCategorias()
                .OrderBy(r => r.Prioridad)
                .ToList();
            ReglasCategorias = new ObservableCollection<CategoriaRegla>(reglas);
            ReglaSeleccionada = ReglasCategorias.FirstOrDefault();

            GuardarCommand = new RelayCommand(EjecutarGuardado);
            AplicarFiltrosCommand = new RelayCommand(EjecutarAplicarFiltros);
            AgregarCategoriaCommand = new RelayCommand(AgregarCategoria);
            EliminarCategoriaCommand = new RelayCommand(EliminarCategoria);
            SubirPrioridadCommand = new RelayCommand(SubirPrioridad);
            BajarPrioridadCommand = new RelayCommand(BajarPrioridad);
            RestaurarFiltrosCommand = new RelayCommand(RestaurarFiltrosPorDefecto);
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
            SpreadSheetId = GoogleSheetUrlParser.ExtraerSpreadSheetId(value);
        }

        partial void OnTextoPruebaArticuloChanged(string value)
        {
            ActualizarSimulador();
        }

        public void ActualizarSimulador()
        {
            if (string.IsNullOrWhiteSpace(TextoPruebaArticulo))
            {
                ResultadoPruebaCategoria = "Escribí o pegá el título de un artículo para probar...";
                return;
            }

            string clave = _categoryClassifier.ClasificarDescripcion(TextoPruebaArticulo, ReglasCategorias);
            var reglaEncontrada = ReglasCategorias.FirstOrDefault(r => r.Clave == clave);
            string nombreMostrar = reglaEncontrada != null ? reglaEncontrada.NombreMostrar : CategoryClassifier.CategoriaPorDefecto;

            ResultadoPruebaCategoria = $"→ Caería en: {nombreMostrar}";
        }

        private void AgregarCategoria()
        {
            var nueva = new CategoriaRegla
            {
                Clave = $"Cat_{Guid.NewGuid():N}".Substring(0, 12),
                NombreMostrar = "Nueva Categoría",
                Prioridad = ReglasCategorias.Count + 1
            };

            ReglasCategorias.Add(nueva);
            RecalcularNumerosPrioridad();
            ReglaSeleccionada = nueva;
            ActualizarSimulador();
        }

        private void EliminarCategoria()
        {
            if (ReglaSeleccionada == null) return;

            if (ReglasCategorias.Count <= 1)
            {
                MessageBox.Show("Debe quedar al menos una categoría configurada.", "Aviso", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                $"¿Eliminar la categoría '{ReglaSeleccionada.NombreMostrar}'? Los artículos que coincidían pasarán a evaluarse en las siguientes reglas o en Miscelaneous.",
                "Eliminar Categoría",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm == MessageBoxResult.Yes)
            {
                int idx = ReglasCategorias.IndexOf(ReglaSeleccionada);
                ReglasCategorias.Remove(ReglaSeleccionada);
                RecalcularNumerosPrioridad();

                if (ReglasCategorias.Count > 0)
                    ReglaSeleccionada = ReglasCategorias[Math.Min(idx, ReglasCategorias.Count - 1)];

                ActualizarSimulador();
            }
        }

        private void SubirPrioridad()
        {
            if (ReglaSeleccionada == null) return;
            int idx = ReglasCategorias.IndexOf(ReglaSeleccionada);
            if (idx > 0)
            {
                var item = ReglaSeleccionada;
                ReglasCategorias.Move(idx, idx - 1);
                RecalcularNumerosPrioridad();
                ReglaSeleccionada = item;
                ActualizarSimulador();
            }
        }

        private void BajarPrioridad()
        {
            if (ReglaSeleccionada == null) return;
            int idx = ReglasCategorias.IndexOf(ReglaSeleccionada);
            if (idx >= 0 && idx < ReglasCategorias.Count - 1)
            {
                var item = ReglaSeleccionada;
                ReglasCategorias.Move(idx, idx + 1);
                RecalcularNumerosPrioridad();
                ReglaSeleccionada = item;
                ActualizarSimulador();
            }
        }

        private void RecalcularNumerosPrioridad()
        {
            for (int i = 0; i < ReglasCategorias.Count; i++)
            {
                ReglasCategorias[i].Prioridad = i + 1;
            }
        }

        private void RestaurarFiltrosPorDefecto()
        {
            var confirm = MessageBox.Show(
                "¿Seguro que querés restaurar todos los filtros de categorías a sus valores originales?",
                "Restaurar Filtros",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm == MessageBoxResult.Yes)
            {
                var defaults = _configService.ObtenerReglasPorDefecto().OrderBy(r => r.Prioridad).ToList();
                ReglasCategorias = new ObservableCollection<CategoriaRegla>(defaults);
                ReglaSeleccionada = ReglasCategorias.FirstOrDefault();
                ActualizarSimulador();
            }
        }

        private void EjecutarAplicarFiltros()
        {
            try
            {
                RecalcularNumerosPrioridad();
                _configService.GuardarReglasCategorias(ReglasCategorias.ToList());
                ActualizarSimulador();

                MessageBox.Show("¡Filtros aplicados! Ya podés seguir editando o probar artículos.",
                                "Filtros Aplicados", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Error al aplicar filtros", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void EjecutarGuardado()
        {
            try
            {
                var nuevaConfig = new ConfigurationModel
                {
                    UrlPlanilla = UrlPlanilla?.Trim(),
                    SpreadSheetId = SpreadSheetId?.Trim(),
                    ImpresoraEtiquetas = ImpresoraSeleccionada,
                    EsModoOscuro = _themeService.EsModoOscuro,
                    EnviaUsuario = EnviaUsuario?.Trim(),
                    EnviaContrasena = EnviaContrasena,
                    EnviaToken = EnviaToken?.Trim()
                };

                _configService.GuardarConfiguracion(nuevaConfig);

                RecalcularNumerosPrioridad();
                _configService.GuardarReglasCategorias(ReglasCategorias.ToList());

                SpreadSheetId = nuevaConfig.SpreadSheetId;

                MessageBox.Show("¡Ajustes y filtros guardados con éxito!",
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