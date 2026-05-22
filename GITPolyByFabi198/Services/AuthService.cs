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
        private readonly string _host = "git.gestionresellers.com.ar";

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
            _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/143.0.0.0 Safari/537.36");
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
            var loginUrl = "https://git.gestionresellers.com.ar/login";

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
            Uri uri = new Uri($"https://{_host}");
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

        public async Task<List<JsonElement>> DescargarTodasLasOrdenesAsync(string tiendaId)
        {
            string urlFeeder = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_feeder";
            var todasLasOrdenes = new List<JsonElement>();

            int paginaActual = 1;
            bool hayMasPaginas = true;

            while (hayMasPaginas)
            {
                var formData = new Dictionary<string, string>
        {
            { "search_by", "search" },
            { "customer", "" },
            { "courier", "" },
            { "branch_office", "" },
            { "shipment_method", "" },
            { "employee_id", tiendaId },
            { "warehouse_id", "" },
            { "tg_paginate_orders_no", paginaActual.ToString() },
            { "_", "" }
        };

                try
                {
                    string jsonResponse = await PostJsonFeederAsync(urlFeeder, formData);

                    using (JsonDocument doc = JsonDocument.Parse(jsonResponse))
                    {
                        JsonElement root = doc.RootElement;

                        if (root.TryGetProperty("orders", out JsonElement ordersArray) && ordersArray.ValueKind == JsonValueKind.Array)
                        {
                            int cantidadDeOrdenesEnPagina = ordersArray.GetArrayLength();

                            if (cantidadDeOrdenesEnPagina == 0)
                            {
                                hayMasPaginas = false;
                                break;
                            }

                            foreach (JsonElement orden in ordersArray.EnumerateArray())
                            {
                                todasLasOrdenes.Add(orden.Clone());
                            }

                            paginaActual++;
                        }
                        else
                        {
                            hayMasPaginas = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error en página {paginaActual}: {ex.Message}");
                    hayMasPaginas = false;
                }
            }

            return todasLasOrdenes;
        }

        public HttpClient GetHttpClient()
        {
            return _httpClient;
        }


        public CookieContainer GetCookieContainer() => _cookieContainer;
    }
}