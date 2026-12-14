using GITPolyByFabi198.Moldes;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services
{
    public class AuthService
    {

        private static readonly Lazy<AuthService> _instance =
            new Lazy<AuthService>(() => new AuthService());

        public static AuthService Instance => _instance.Value;

        private HttpClient _httpClient;
        private HttpClientHandler _handler;
        private CookieContainer _cookieContainer;

        private AuthService()
        {

            InicializarEntorno();


            _cookieContainer = new CookieContainer();

            _handler = new HttpClientHandler
            {
                UseCookies = true,
                CookieContainer = _cookieContainer
            };

            _httpClient = new HttpClient(_handler);

            // Configuramos exactamente el mismo User-Agent de tu app de Android
            _httpClient.DefaultRequestHeaders.Clear();
            _httpClient.DefaultRequestHeaders.Add("User-Agent", UrlModel.UserAgent);
        }

        public void InicializarEntorno()
        {
            _cookieContainer = new CookieContainer();
            var handler = new HttpClientHandler { CookieContainer = _cookieContainer };
            _httpClient = new HttpClient(handler);
        }

        public async Task<bool> LoginAsync(string username, string password)
        {
            // Apuntamos al endpoint exacto que usás en Android (/login)
            var loginUrl = UrlModel.Login;

            var payload = new Dictionary<string, string>
            {
                { "user_name", username },
                { "password", password },
                { "login", "Login" }
            };

            var content = new FormUrlEncodedContent(payload);

            try
            {
                // Tiramos el POST de forma idéntica a OkHttp
                HttpResponseMessage response = await _httpClient.PostAsync(loginUrl, content);

                if (!response.IsSuccessStatusCode)
                {
                    throw new Exception($"Error HTTP {response.StatusCode}");
                }

                // Replicamos la validación de tu SessionCookieJar de Android
                return HasSessionActive();
            }
            catch (Exception ex)
            {
                throw new Exception($"Error de red o autenticación: {ex.Message}");
            }
        }

        // Este método emula tu función 'hasSession()' de Android buscando el session_id
        public bool HasSessionActive()
        {
            Uri uri = new Uri(UrlModel.BaseUrl);
            CookieCollection cookies = _cookieContainer.GetCookies(uri);

            foreach (Cookie cookie in cookies)
            {
                if (cookie.Name == "session_id")
                {
                    return true; // Encontró el token/cookie de sesión, login exitoso
                }
            }

            return false;
        }

        
        public async Task<string> GetHtmlPageAsync(string targetUrl)
        {
            try
            {
                HttpResponseMessage response = await _httpClient.GetAsync(targetUrl);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStringAsync();
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al raspar los datos: {ex.Message}");
            }
        }

        public async Task<string> PostJsonFeederAsync(string targetUrl, Dictionary<string, string> parameters)
        {
            var content = new FormUrlEncodedContent(parameters);
            HttpResponseMessage response = await _httpClient.PostAsync(targetUrl, content);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        public HttpClient GetHttpClient()
        {
            return _httpClient;
        }


        public CookieContainer GetCookieContainer() => _cookieContainer;
    }
}