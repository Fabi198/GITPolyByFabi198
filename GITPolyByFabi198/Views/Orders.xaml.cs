using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.IO;

namespace GITPolyByFabi198.Views
{
    /// <summary>
    /// Lógica de interacción para Orders.xaml
    /// </summary>
    public partial class Orders : Window
    {

        private readonly AuthService _authService;
        private string _urlDescargaEtiqueta = string.Empty;
        private bool _webViewInicializado = false;
        private string _idOrdenMain = "";
        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();


        public Orders(AuthService authService)
        {
            InitializeComponent();

            _authService = authService;

            this.Loaded += Orders_Loaded;

            LstAbiertas.ItemsSource = OrdenesAbiertas;
            LstCerradas.ItemsSource = OrdenesCerradas;
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                // 1. Inicializamos el WebView2 de forma limpia al arrancar la pantalla
                await WebPreview.EnsureCoreWebView2Async(null);

                // 2. Extraemos el session_id del AuthService del Login
                var cookies = _authService.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
                string sessionIdValue = "";
                foreach (Cookie c in cookies)
                {
                    if (c.Name == "session_id") { sessionIdValue = c.Value; break; }
                }

                if (!string.IsNullOrEmpty(sessionIdValue))
                {
                    // 3. Clavamos la cookie de forma permanente en el perfil de Chromium
                    var cookieManager = WebPreview.CoreWebView2.CookieManager;
                    var chromiumCookie = cookieManager.CreateCookie("session_id", sessionIdValue, "git.gestionresellers.com.ar", "/");
                    cookieManager.AddOrUpdateCookie(chromiumCookie);
                }

                _webViewInicializado = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al inicializar el entorno de navegación: {ex.Message}");
            }
        }


        private async Task ProcesarBusquedaDeOrdenAsync(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            this.Cursor = Cursors.Wait;

            try
            {
                // Guardamos el ID en la variable global para que el NavigationCompleted sepa a quién vigilar
                _idOrdenMain = idOrden;

                // Descargamos el HTML de la orden para el raspado de datos de tus TextBlocks en negro
                string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                // Mapeo de campos de texto (Rellenamos tus Labels/TextBlocks de la derecha)
                TxtTituloOrden.Text = $"Despacho de la Orden de Venta ID {idOrden}";
                TxtFechaOrden.Text = "Fecha: " + ExtractTdValue(doc, "Fecha");
                TxtClienteOrden.Text = "Cliente: " + ExtractTdValue(doc, "Cliente");
                TxtTransporteOrden.Text = "Transporte: " + ExtractTdValue(doc, "Transporte");
                TxtNotasOrden.Text = "Notas: " + ExtractTdValue(doc, "Notas");
                TxtNotasInternasOrden.Text = "Notas Internas:\n" + ExtractTdValue(doc, "Notas Internas");

                await CargarEtiquetaOrdenAsync(idOrden);

                // Hacemos visible el panel de la derecha
                OrderDetails.Visibility = Visibility.Visible;

                // Cambiamos el link del WebView2 (aprovechando que ya tiene la sesión guardada)
                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=')]");
                if (ajaxNode != null)
                {
                    string urlAjaxCompleta = "https://git.gestionresellers.com.ar" + ajaxNode.GetAttributeValue("href", "");
                    WebPreview.CoreWebView2.Navigate(urlAjaxCompleta);
                }
                else
                {
                    // Contingencia si no encuentra el nodo AJAX específico
                    WebPreview.CoreWebView2.Navigate(urlOrden);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar la orden {idOrden}: {ex.Message}");
            }
            finally
            {
                this.Cursor = Cursors.Arrow;
            }
        }

        private async void LstAbiertas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            
            if (LstAbiertas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                
                await ProcesarBusquedaDeOrdenAsync(ordenSeleccionada.Id);
            }
        }

        private async void SearchOrderButton_Click(object sender, RoutedEventArgs e)
        {
            string idOrden = OrderIdTextBox.Text.Trim();
            await ProcesarBusquedaDeOrdenAsync(idOrden);

        }

        private string ExtractTdValue(HtmlDocument doc, string headerText)
        {
            var node = doc.DocumentNode.SelectSingleNode($"//th[text()='{headerText}']/following-sibling::td");
            return node != null ? node.InnerText.Trim() : "";
        }

        private async Task CargarEtiquetaOrdenAsync(string idOrden)
        {
            string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={idOrden}";


            var formData = new Dictionary<string, string>
            {
                { "tg_paginate_documents_no", "1" },
                { "_", "" }
            };

            try
            {

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);


                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (root.TryGetProperty("documents", out JsonElement documents) && documents.GetArrayLength() > 0)
                    {
                        JsonElement primerDoc = documents[0];
                        string nombrePdf = primerDoc.GetProperty("name").GetString();
                        string downloadHtml = primerDoc.GetProperty("download").GetString();


                        HtmlDocument linkDoc = new HtmlDocument();
                        linkDoc.LoadHtml(downloadHtml);
                        var aTag = linkDoc.DocumentNode.SelectSingleNode("//a");

                        if (aTag != null)
                        {
                            _urlDescargaEtiqueta = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/" + aTag.GetAttributeValue("href", "");


                            BtnEtiqueta.Content = nombrePdf;
                            BtnEtiqueta.Visibility = Visibility.Visible;
                        }
                    }
                    else
                    {
                        BtnEtiqueta.Visibility = Visibility.Collapsed;
                    }
                }
            }
            catch
            {
                BtnEtiqueta.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_urlDescargaEtiqueta))
            {

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = _urlDescargaEtiqueta,
                    UseShellExecute = true
                });
            }
        }

        private async void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            string idTienda = ObtenerIdTiendaSeleccionada();
            if (string.IsNullOrEmpty(idTienda)) return;

            // Bloqueo rápido de interfaz solo para la primera consulta masiva
            this.Cursor = Cursors.Wait;
            OrdenesAbiertas.Clear();
            OrdenesCerradas.Clear();

            try
            {
                // ETAPA 1: Traemos el feeder masivo (Páginas dinámicas)
                List<JsonElement> todasLasOrdenes = await _authService.DescargarTodasLasOrdenesAsync(idTienda);

                foreach (JsonElement orden in todasLasOrdenes)
                {
                    // Filtro Mercado Envíos
                    string mlCarrier = orden.GetProperty("ml_carrier").GetString() ?? "";
                    if (!mlCarrier.Contains("MERCADO ENVÍOS")) continue;

                    // Filtro Cerradas de antes
                    string claseCss = "";
                    if (orden.TryGetProperty("__row_attributes", out JsonElement rowAttrs) && rowAttrs.TryGetProperty("class", out JsonElement classProp))
                    {
                        claseCss = classProp.GetString() ?? "";
                    }
                    if (claseCss == "all_pls_closed") continue;

                    string actionsHtml = orden.GetProperty("actions").GetString() ?? "";
                    string idOrden = ExtraerIdDeActions(actionsHtml);

                    // Clavamos la orden en pantalla AL INSTANTE solo con el ID.
                    // Visualmente el usuario va a ver: "1589334 - Cargando... - Cargando artículo..."
                    OrdenesAbiertas.Add(new OrdenModel { Id = idOrden });
                }

                // Desbloqueamos el cursor rápido porque el usuario ya puede operar
                this.Cursor = Cursors.Arrow;

                // ETAPA 2: Disparamos el enriquecimiento en segundo plano (SIN usar await)
                // Esto hace que corra en paralelo mientras el usuario cliquea o busca cosas
                _ = EnriquecerDatosEnSegundoPlanoAsync();
            }
            catch (Exception ex)
            {
                this.Cursor = Cursors.Arrow;
                MessageBox.Show($"Error inicial: {ex.Message}");
            }

        }

        private async Task EnriquecerDatosEnSegundoPlanoAsync()
        {
            // Hacemos una copia local de los IDs actuales para iterar seguros
            List<string> idsAProcesar = OrdenesAbiertas.Select(o => o.Id).ToList();

            foreach (string id in idsAProcesar)
            {
                try
                {
                    // 1. Buscamos el artículo (HTML individual)
                    string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={id}";
                    string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                    HtmlDocument doc = new HtmlDocument();
                    doc.LoadHtml(htmlContent);

                    var nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tbody//tr[contains(@class,'even') or contains(@class,'odd')][1]/td[2]") ??
                      doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tr[1]/td[2]");

                    string articuloScrapeado = "Sin descripción";

                    if (nodoDescripcion != null)
                    {
                        // Limpiamos espacios raros o saltos de línea que a veces mete el sistema viejo
                        articuloScrapeado = System.Net.WebUtility.HtmlDecode(nodoDescripcion.InnerText.Trim());
                    }

                    // 2. Buscamos el PDF (JSON de documentos)
                    string etiquetaScrapeada = "Sin Etiqueta";
                    string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={id}";
                    var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                    string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                    using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                    {
                        JsonElement root = jsonDoc.RootElement;
                        if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                        {
                            string namePdf = docs[0].GetProperty("name").GetString() ?? "";
                            etiquetaScrapeada = FormatearNombreEtiqueta(namePdf); // Tu lógica de Substring
                        }
                    }

                    // 3. ¡REGLA DE SEGURIDAD ABSOLUTA!: Buscamos el ítem por el número de orden exacto
                    // Evitamos buscar por posición, por si la lista cambió mientras hacíamos el GET web.
                    var ordenAModificar = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);

                    if (ordenAModificar != null)
                    {
                        // Al setear estos valores, la interfaz INotifyPropertyChanged se dispara 
                        // y el renglón de la pantalla se edita mágicamente en tiempo real.
                        ordenAModificar.Descripcion = articuloScrapeado;
                        ordenAModificar.Etiqueta = etiquetaScrapeada;
                    }
                }
                catch
                {
                    // Si falla una orden en particular, la salteamos para que siga completando el resto de la tanda
                    var ordenFallida = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                    if (ordenFallida != null)
                    {
                        ordenFallida.Etiqueta = "Error";
                        ordenFallida.Descripcion = "Detalle no disponible temporalmente";
                    }
                }

                // Opcional: Le metemos un delay de 100ms entre consultas para no saturar el servidor viejo de tu laburo
                await Task.Delay(100);
            }
        }

        private async Task<bool> VerificarSiOrdenSigueAbiertaAsync(string idOrden)
        {
            // Armamos la URL individual de la orden
            string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";

            try
            {
                // Consultamos el HTML por detrás usando el HttpClient con la sesión activa
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                // REGLA 1: Si el sistema la entregó y la sacó de circulación, el HTML va a venir vacío,
                // o te va a redirigir al index/login, o va a decir que no existe.
                if (string.IsNullOrEmpty(htmlContent) ||
                    htmlContent.Contains("Bienvenidos a GIT") ||
                    htmlContent.Contains("Lista de Ordenes de Venta"))
                {
                    // Si desapareció o te sacó de la página, es porque se cerró/entregó por sistema
                    return false;
                }

                // Cargamos el HTML para analizarlo con AgilityPack
                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                // REGLA 2: Buscamos si en la tabla general de la orden ya figura la clase de cerrada.
                // El feeder masivo usaba la clase "all_pls_closed" en el tr. Vamos a ver si en esta vista
                // individual aparece el texto "Cerrado" o si las listas de empaque figuran como completadas.
                var nodoCerrado = doc.DocumentNode.SelectSingleNode("//td[contains(text(), 'Cerrado')]") ??
                                  doc.DocumentNode.SelectSingleNode("//span[contains(text(), 'Cerrada')]");

                if (nodoCerrado != null)
                {
                    return false; // Encontró indicios de que está cerrada
                }

                // REGLA 3: Chequeamos las listas de empaque. El HTML original dice "X lista(s) de empaque en progreso".
                // Si dice "0 lista(s) de empaque en progreso", significa que se terminó el laburo ahí adentro.
                var nodoProgreso = doc.DocumentNode.SelectSingleNode("//p[contains(text(), '0 lista(s) de empaque en progreso')]");
                if (nodoProgreso != null)
                {
                    return false; // No hay nada en progreso, se cerró
                }

                // Si pasó todos los filtros y el HTML está intacto con cosas en progreso, sigue abierta
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al verificar estado de orden {idOrden}: {ex.Message}");

                // REGLA DE ORO: Si da un error de red porque el endpoint tiró un 404 o 500 al no encontrar 
                // la orden (caso típico de cuando se entrega y el sistema viejo borra el sub-enlace), 
                // asumimos a fines prácticos que ya se cerró.
                return false;
            }
        }

        private async Task VerificarYActualizarListasLuegoDeAccion(string idOrdenProcesada)
        {
            bool sigueAbierta = await VerificarSiOrdenSigueAbiertaAsync(idOrdenProcesada);

            if (!sigueAbierta)
            {
                // Buscamos el objeto por ID de forma directa
                var ordenCompleta = OrdenesAbiertas.FirstOrDefault(o => o.Id == idOrdenProcesada);

                if (ordenCompleta != null)
                {
                    OrdenesAbiertas.Remove(ordenCompleta);
                    OrdenesCerradas.Add(ordenCompleta); // Se mueve conservando su PDF y descripción ya cargados
                }
            }
        }

        private async Task<string> GenerarStringDeOrdenAsync(string idOrden)
        {
            try
            {
                // A) Traemos el HTML individual para sacar el artículo
                string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);

                // Selector XPath para buscar el primer tr de la tabla "widget" (la de artículos)
                // Tomamos la columna 1 que es la "Descripcion"
                var nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']/tbody/tr[1]/td[@class='col_1' or @lang='NO_LOCALE'][2]");

                // Si el XPath directo falla por estructura, buscamos el primer td hermano del Articulo ID
                if (nodoDescripcion == null)
                {
                    nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]/td[2]");
                }

                string descripcionArticulo = nodoDescripcion != null ? nodoDescripcion.InnerText.Trim() : "Sin descripción de artículo";

                // B) Consultamos el feeder_documents para masticar el nombre de la etiqueta
                string etiquetaFormateada = "Sin Etiqueta";
                string urlFeeder = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/feeder_documents?sales_order={idOrden}";
                var formData = new Dictionary<string, string> { { "tg_paginate_documents_no", "1" }, { "_", "" } };

                string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);
                using (JsonDocument jsonDoc = JsonDocument.Parse(jsonResponse))
                {
                    JsonElement root = jsonDoc.RootElement;
                    if (root.TryGetProperty("documents", out JsonElement docs) && docs.GetArrayLength() > 0)
                    {
                        string namePdf = docs[0].GetProperty("name").GetString() ?? ""; // Ejemplo: "mercadoenvio_47085152576.pdf"
                        etiquetaFormateada = FormatearNombreEtiqueta(namePdf);
                    }
                }

                // C) Retornamos el hermoso String consolidado que querías
                // Resultado: "1589334 - 2576 - Mouse Logitech Mx Master 3S..."
                return $"{idOrden} - {etiquetaFormateada} - {descripcionArticulo}";
            }
            catch
            {
                // Si una orden individual falla (ej. se entregó justo en ese segundo), devolvemos un genérico
                return $"{idOrden} - Error al raspar datos - Detalle no disponible";
            }
        }

        
        private string FormatearNombreEtiqueta(string namePdf)
        {
            if (string.IsNullOrEmpty(namePdf)) return "Sin Etiqueta";

            string nombreSinExt = System.IO.Path.GetFileNameWithoutExtension(namePdf).ToLower(); // "mercadoenvio_47085152576"

            // Regla 1: Si empieza con "mercadoenvios" o "mercadoenvio"
            if (nombreSinExt.StartsWith("mercadoenvio"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    return nombreSinExt.Substring(nombreSinExt.Length - 4); // Últimos 4 dígitos
                }
            }
            // Regla 2: Si empieza con E o I
            else if (nombreSinExt.StartsWith("e") || nombreSinExt.StartsWith("i"))
            {
                if (nombreSinExt.Length >= 4)
                {
                    // "E" + los últimos 4 dígitos
                    return "E" + nombreSinExt.Substring(nombreSinExt.Length - 4);
                }
            }

            return namePdf; // Contingencia: si no cumple ninguna regla, deja el nombre original
        }

        private string ExtraerIdDeActions(string actionsHtml)
        {
            // Extrae el ID usando AgilityPack rápido del href
            HtmlDocument doc = new HtmlDocument();
            doc.LoadHtml(actionsHtml);
            var aTag = doc.DocumentNode.SelectSingleNode("//a");
            if (aTag != null)
            {
                string href = aTag.GetAttributeValue("href", ""); // "/modulos/sales_orders/edit?id=1517141"
                int index = href.IndexOf("id=");
                if (index != -1) return href.Substring(index + 3);
            }
            return "000000";
        }

        private string ObtenerIdTiendaSeleccionada()
        {
            
            if (ComboTiendas.SelectedItem is ComboBoxItem selectedItem)
            {
                return selectedItem.Tag.ToString();
            }

            return "";
        }
    }
}
