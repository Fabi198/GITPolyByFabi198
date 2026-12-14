using GITPolyByFabi198.Interfaces;
using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.EnviaServices
{
    internal class EnviaApiClient
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private readonly IConfigurationService _configService;

        public EnviaApiClient(IConfigurationService configService)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
        }

        private string ObtenerBearerToken()
        {
            var config = _configService.CargarConfiguracion();
            if (config == null || string.IsNullOrWhiteSpace(config.EnviaToken))
                throw new InvalidOperationException("No hay un Token / API Key de Envia.com configurado. Cargalo en la pantalla de Configuración.");

            return config.EnviaToken.Trim();
        }

        private HttpRequestMessage CrearRequest(HttpMethod method, string url, object body = null)
        {
            var req = new HttpRequestMessage(method, url);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ObtenerBearerToken());
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            req.Headers.TryAddWithoutValidation("Origin", "https://shipping.envia.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://shipping.envia.com/");

            if (body != null)
            {
                string json = body is string s ? s : JsonSerializer.Serialize(body);
                req.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            return req;
        }

        public async Task<string> GetStringAsync(string url)
        {
            using var req = CrearRequest(HttpMethod.Get, url);
            using var resp = await _httpClient.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStringAsync();
        }

        public async Task<string> PostJsonAsync(string url, object payload, bool ensureSuccess = true)
        {
            using var req = CrearRequest(HttpMethod.Post, url, payload);
            using var resp = await _httpClient.SendAsync(req);
            if (ensureSuccess)
                resp.EnsureSuccessStatusCode();

            return await resp.Content.ReadAsStringAsync();
        }

        public async Task<string> PutJsonAsync(string url, object payload)
        {
            using var req = CrearRequest(HttpMethod.Put, url, payload);
            using var resp = await _httpClient.SendAsync(req);
            resp.EnsureSuccessStatusCode();
            return await resp.Content.ReadAsStringAsync();
        }

        public Task<byte[]> DownloadBytesAsync(string url) => _httpClient.GetByteArrayAsync(url);
    }
}