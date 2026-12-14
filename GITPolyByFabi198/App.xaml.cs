using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services.ConfigServices;
using System.Windows;

namespace GITPolyByFabi198
{
    public partial class App : Application
    {
        public static ProfileModel PerfilActivo { get; set; }
        public static AppServices Services { get; private set; }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            Services = new AppServices();
            Services.Theme.InicializarDesdeConfig();

            // Si quitás StartupUri="MainWindow.xaml" de App.xaml, podés abrir MainWindow directo con sus dependencias inyectadas:
            // var mainWindow = new MainWindow(Services.Auth, Services.Profile);
            // mainWindow.Show();
        }
    }
}