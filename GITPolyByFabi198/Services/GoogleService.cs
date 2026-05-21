using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class GoogleService
    {

        private static readonly Lazy<GoogleService> _instance = new Lazy<GoogleService>(() => new GoogleService());
        public static GoogleService Instance => _instance.Value;

        private readonly string _jsonFilePath = "gitpolybyfabi198-a118ca377a08.json";
        private readonly string _applicationName = "GITPolyByFabi198";

        public SheetsService Service { get; private set; }

        private GoogleService()
        {
            InitializeGoogleSheetsService();
        }

        private void InitializeGoogleSheetsService()
        {
            try
            {
                GoogleCredential credential;

                
                using (var stream = new FileStream(_jsonFilePath, FileMode.Open, FileAccess.Read))
                {
                    credential = GoogleCredential.FromStream(stream)
                        .CreateScoped(
                            SheetsService.Scope.Spreadsheets,
                            SheetsService.Scope.Drive
                        );
                }

                
                Service = new SheetsService(new BaseClientService.Initializer()
                {
                    HttpClientInitializer = credential,
                    ApplicationName = _applicationName
                });
            }
            catch (Exception ex)
            {
                throw new Exception($"Error fatal al inicializar Google Sheets: {ex.Message}", ex);
            }
        }

    }
}
