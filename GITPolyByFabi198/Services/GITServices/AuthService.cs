using GITPolyByFabi198.Interfaces;
using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.GITServices
{
    public class AuthService : IAuthService
    {
        private static readonly Lazy<AuthService> _instance =
            new Lazy<AuthService>(() => new AuthService());

        public static AuthService Instance => _instance.Value;

        private HttpClient _httpClient;
        private HttpClientHandler _handler;
        private CookieContainer _cookieContainer;

        private AuthService()
        {
            ResetSession();
        }

        public void ResetSession()
        {
            _cookieContainer = new CookieContainer();

            _handler = new HttpClientHandler
            {
                UseCookies = true,
                CookieContainer = _cookieContainer
            };

            _httpClient = new HttpClient(_handler);
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", UrlModel.UserAgent);
        }

        public async Task<bool> LoginAsync(string username, string password)
        {
            var payload = new Dictionary<string, string>
            {
                { "user_name", username },
                { "password", password },
                { "login", "Login" }
            };

            using var content = new FormUrlEncodedContent(payload);

            try
            {
                using HttpResponseMessage response = await _httpClient.PostAsync(UrlModel.Login, content);

                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException($"Error HTTP {(int)response.StatusCode} ({response.StatusCode})");

                return HasSessionActive();
            }
            catch (Exception ex)
            {
                throw new Exception($"Error de red o autenticación: {ex.Message}", ex);
            }
        }

        public bool HasSessionActive()
        {
            var uri = new Uri(UrlModel.BaseUrl);
            CookieCollection cookies = _cookieContainer.GetCookies(uri);

            return cookies.Cast<Cookie>().Any(c => c.Name == "session_id" && !string.IsNullOrEmpty(c.Value));
        }

        public async Task<string> GetHtmlPageAsync(string targetUrl, CancellationToken cancellationToken = default)
        {
            try
            {
                using HttpResponseMessage response = await _httpClient.GetAsync(targetUrl, cancellationToken);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al obtener página HTML: {ex.Message}", ex);
            }
        }

        public async Task<string> PostJsonFeederAsync(
            string targetUrl,
            Dictionary<string, string> parameters,
            CancellationToken cancellationToken = default)
        {
            using var content = new FormUrlEncodedContent(parameters);
            using HttpResponseMessage response = await _httpClient.PostAsync(targetUrl, content, cancellationToken);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        public HttpClient GetHttpClient() => _httpClient;

        public CookieContainer GetCookieContainer() => _cookieContainer;
    }
}