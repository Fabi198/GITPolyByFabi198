using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.Services.EnviaServices;
using GITPolyByFabi198.Services.GITServices;
using GITPolyByFabi198.Services.GoogleServices;
using GITPolyByFabi198.Services.LabelServices;
using GITPolyByFabi198.Services.OrderServices;
using GITPolyByFabi198.Services.ProfileServices;
using GITPolyByFabi198.ViewModels;

namespace GITPolyByFabi198.Services.ConfigServices
{
    public class AppServices
    {
        public IConfigurationService Configuration { get; }
        public ICategoryClassifier CategoryClassifier { get; }
        public IThemeService Theme { get; }
        public IAuthService Auth { get; }
        public IGoogleService Google { get; }
        public IEnviaService Envia { get; }
        public IQRService Qr { get; }
        public IPrintService Print { get; }
        public ILabelService Label { get; }
        public IOrdersService Orders { get; }
        public IStockService Stock { get; }
        public IAvatarProcessor AvatarProcessor { get; }
        public IProfileService Profile { get; }
        public IWebViewService WebView { get; }
        public IWeeklyHistoryRepository WeeklyHistory { get; }

        public AppServices()
        {
            Configuration = new ConfigurationService();
            CategoryClassifier = new CategoryClassifier();
            Theme = new ThemeService(Configuration);
            Auth = AuthService.Instance;
            Google = new GoogleService(Configuration);
            Envia = new EnviaService(Configuration);
            Qr = new QRService();
            Print = new PrintService(Configuration);
            Label = new LabelService(Auth, Google, Qr, Print);
            Orders = new OrdersService(Auth, Label, Google, Envia);
            Stock = new StockService(Auth);
            AvatarProcessor = new AvatarProcessor();
            Profile = new ProfileService(AvatarProcessor);
            WebView = new WebViewService();
            WeeklyHistory = new WeeklyHistoryRepository();
        }

        public OrdersViewModel CreateOrdersViewModel() => new(
            Google,
            Auth,
            Orders,
            Label,
            Envia,
            Configuration,
            CategoryClassifier,
            WeeklyHistory);

        public ConfigurationViewModel CreateConfigurationViewModel() => new(
            Configuration,
            CategoryClassifier,
            Theme);
    }
}