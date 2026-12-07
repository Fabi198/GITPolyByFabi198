using GITPolyByFabi198.Moldes;
using System.Configuration;
using System.Data;
using System.Windows;

namespace GITPolyByFabi198
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {

        public static ProfileModel PerfilActivo { get; set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            Services.ThemeService.Instance.InicializarDesdeConfig();
        }

    }

}
