using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using GITPolyByFabi198.ViewModels;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using HtmlAgilityPack;
using IronBarCode;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace GITPolyByFabi198.Views
{
   
    public partial class Orders : Window
    {
        private OrdersViewModel _viewModel => (OrdersViewModel)this.DataContext;
        private readonly AuthService _authService = AuthService.Instance;
        private readonly GoogleService _googleService = GoogleService.Instance;
        private readonly WebViewService _webViewService = WebViewService.Instance;
        private readonly LabelService _labelService = new LabelService();
        private string _urlDescargaEtiqueta = string.Empty;
        private bool _webViewInicializado = false;
        private string _idOrdenMain = "";
        private bool _descargadorCorriendo = false;
        private string _urlOrdenOriginal = null;
        private string _nombreEtiMain = "";
        private string _nombrePestanaFlex = "";

        private DispatcherTimer _timerFlexEnVivo;
        



        public Orders()
        {
            InitializeComponent();

            this.DataContext = new OrdersViewModel();

            this.Loaded += Orders_Loaded;


            _timerFlexEnVivo = new DispatcherTimer();
            _timerFlexEnVivo.Interval = TimeSpan.FromSeconds(15);
            _timerFlexEnVivo.Tick += TimerFlexEnVivo_Tick;
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {

                await WebPreview.EnsureCoreWebView2Async(null);

                var cookiesGIT = AuthService.Instance.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
                string sessionIdValue = cookiesGIT["session_id"]?.Value;

                if (!string.IsNullOrEmpty(sessionIdValue))
                {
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

            WebPreview.SourceChanged += async (s, args) =>
            {
                await Task.Delay(200);
                if (_webViewService.OnSourceChanged(WebPreview.Source.ToString(), _urlOrdenOriginal))
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(JSInjectionModel.scriptInyeccionCompleta(App.PerfilActivo.Username, App.PerfilActivo.Password));
                } else
                {
                    string urlDestino = _urlOrdenOriginal;
                    if (string.IsNullOrWhiteSpace(urlDestino)) return;

                    if (!Uri.IsWellFormedUriString(urlDestino, UriKind.Absolute)) return;

                    _urlOrdenOriginal = null;
                    WebPreview.CoreWebView2.Navigate(urlDestino);
                }
            };

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {

                if (!args.IsSuccess) return;

                await Task.Delay(300);

                string urlActual = WebPreview.Source.ToString();
                System.Diagnostics.Debug.WriteLine($"[RADAR LOGIN JS] Resultado de urlActual: {urlActual}");


                var resultado = WebViewService.Instance.OnNavigationCompleted(urlActual, _idOrdenMain);


                if (resultado.EsCheckOut)
                {
                    _viewModel.CerrarOrdenLocal(resultado.IdOrdenAIdCerrar);
                    return;
                }

                WebPreview.Focus();
                try
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync("if(document && document.body) document.body.focus();");
                    if (!string.IsNullOrEmpty(resultado.ScriptParaInyectar))
                    {
                        await WebPreview.CoreWebView2.ExecuteScriptAsync(resultado.ScriptParaInyectar);
                    }
                }
                catch (Exception jsEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Error de inyección: {jsEx.Message}");
                }

            };
        }


        

        private async void LstCerradas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {

            if (LstCerradas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                this.Cursor = Cursors.Wait;
                await Task.Delay(1000);
                this.Cursor = Cursors.Arrow;

                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);

            }
        }

        private async void LstAbiertas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {

            if (LstAbiertas.SelectedItem is OrdenModel ordenSeleccionada)
            {
                this.Cursor = Cursors.Wait;
                await Task.Delay(1000);
                this.Cursor = Cursors.Arrow;

                SearchForOrderFromDifferentAccess(ordenSeleccionada.Id);
            }
        }

        private async void SearchOrderButton_Click(object sender, RoutedEventArgs e)
        {
            this.Cursor = Cursors.Wait;
            await Task.Delay(1000);
            this.Cursor = Cursors.Arrow;

            string idOrden = OrderIdTextBox.Text.Trim();
            SearchForOrderFromDifferentAccess(idOrden);

        }

        private async void SearchForOrderFromDifferentAccess(string idOrden)
        {
            OrdenDetails resultado = await _viewModel.BuscarOrden(idOrden, _webViewInicializado);

            if (resultado != null)
            {
                _idOrdenMain = resultado.Id;
                _viewModel._detallesActuales = resultado;
                _viewModel._mostrarDetalles = true;

                
                if (WebPreview.CoreWebView2 != null && !string.IsNullOrEmpty(resultado.UrlAjaxCompleta))
                {
                    
                    WebPreview.CoreWebView2.Navigate(resultado.UrlAjaxCompleta);
                }
            }
            else
            {
                MessageBox.Show("No se pudo procesar la orden o los servicios no están listos.");
            }
        }

        private async void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_urlDescargaEtiqueta))
            {

                try
                {
                    await _labelService.DescargarEtiqueta(_urlDescargaEtiqueta, _nombreEtiMain, ObtenerIdTiendaSeleccionada(), _nombrePestanaFlex, _idOrdenMain); 
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ocurrió un error al procesar la etiqueta: {ex.Message}",
                                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    this.Cursor = Cursors.Arrow;
                }
            }
        }

        

        // DE ACA PARA ARRIBA ESTA LIMPIO

        

        private async void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            this.Cursor = Cursors.Wait;
            await Task.Delay(2000);
            this.Cursor = Cursors.Arrow;


        }

        public async Task<List<string>> ObtenerOrdenesFlexAbiertasAsync(string idTienda)
        {
            List<string> idsAbiertas = new List<string>();

            // 2. Obtener la fecha del día en formato dd/mm para la pestaña
            string nombrePestana = ""; // Ejemplo: "19/05"


            switch (idTienda)
            {
                case "999":
                    nombrePestana = DateTime.Now.ToString("dd/MM");
                    _nombrePestanaFlex = nombrePestana;
                    break;
                case "998":
                    nombrePestana = DateTime.Now.AddDays(1).ToString("dd/MM");
                    _nombrePestanaFlex = nombrePestana;
                    break;
                default:
                    throw new Exception("ID de tienda no reconocido para formato de pestaña.");
            }


            // 3. Definimos el rango: vamos a leer las columnas C y D (desde la fila 2 para saltar cabeceras)
            // El rango quedará mapeado dinámicamente como: "19/05!C2:D"
            string rango = $"'{nombrePestana}'!C2:D";

            

            try
            {
                // 6. Hacer la petición de lectura a la API
                var request = _googleService.Service.Spreadsheets.Values.Get(_spreadsheetId, rango);
                var response = await request.ExecuteAsync();
                IList<IList<object>> valores = response.Values;

                if (valores != null && valores.Count > 0)
                {
                    foreach (var fila in valores)
                    {
                        // Verificamos que la columna C tenga datos (ID de orden)
                        if (fila.Count > 0 && fila[0] != null && !string.IsNullOrWhiteSpace(fila[0].ToString()))
                        {
                            string idOrden = fila[0].ToString().Trim();

                            // Si la fila tiene menos de 2 elementos, significa que la columna D está totalmente vacía
                            // O si tiene el elemento pero está en blanco.
                            bool columnaD_Vacia = (fila.Count < 2 || fila[1] == null || string.IsNullOrWhiteSpace(fila[1].ToString()));

                            if (columnaD_Vacia)
                            {
                                idsAbiertas.Add(idOrden);
                            }
                        }
                    }
                }
            }
            catch (Google.GoogleApiException ex)
            {
                // Google nos devolvió un error específico de su API
                System.Diagnostics.Debug.WriteLine($"[Google API Error]: {ex.Message}");

                string motivoReal = "";

                switch (ex.HttpStatusCode)
                {
                    case System.Net.HttpStatusCode.NotFound:
                        motivoReal = "ERROR 404: No se encontró el archivo de Sheets. Revisá que el 'spreadsheetId' sea el correcto.";
                        break;

                    case System.Net.HttpStatusCode.Forbidden:
                        motivoReal = "ERROR 403: Acceso Denegado. Asegurate de haber compartido la planilla con el mail largo de la cuenta de servicio como Editor.";
                        break;

                    case System.Net.HttpStatusCode.BadRequest:
                        // El 99% de las veces que la pestaña no existe, Google tira un 400 (Bad Request)
                        motivoReal = $"ERROR 400: Petición incorrecta. Es muy probable que la pestaña '{nombrePestana}' NO exista en el documento, o el rango 'C2:D' esté mal formateado.\nDetalle de Google: {ex.Error.Message}";
                        break;

                    default:
                        motivoReal = $"Error de Google (HTTP {ex.HttpStatusCode}): {ex.Error?.Message ?? ex.Message}";
                        break;
                }

                throw new Exception($"Fallo en la comunicación con Flex Sheets.\n\n{motivoReal}", ex);
            }
            catch (Exception ex)
            {
                // Este catch atrapa errores internos de C# (ej: si se rompe algo al procesar las filas)
                System.Diagnostics.Debug.WriteLine($"[C# Internal Error]: {ex.Message}");
                throw new Exception($"Error interno en la aplicación al procesar los datos de Flex: {ex.Message}", ex);
            }

            return idsAbiertas;
        }

        private async Task Tarea1_DescargarYAgregarPaginasAsync(string tiendaId)
        {
            _descargadorCorriendo = true;
            string urlFeeder = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_feeder";
            int paginaActual = 1;
            bool hayMasPaginas = true;

            App.Current.Dispatcher.Invoke(() =>
            {
                PanelProgresoCarga.Visibility = Visibility.Visible;
                TxtEstadoCarga.Text = "Conectando con Gestión Resellers...";
            });

            while (hayMasPaginas)
            {
                var formData = new Dictionary<string, string>
                {
                    { "search_by", "search" }, { "customer", "" }, { "courier", "" },
                    { "branch_office", "" }, { "shipment_method", "" },
                    { "employee_id", tiendaId }, { "warehouse_id", "" },
                    { "tg_paginate_orders_no", paginaActual.ToString() }, { "_", "" }
                };

                try
                {
                    // Descargamos UNA sola página
                    string jsonResponse = await _authService.PostJsonFeederAsync(urlFeeder, formData);

                    using (JsonDocument doc = JsonDocument.Parse(jsonResponse))
                    {
                        JsonElement root = doc.RootElement;

                        if (root.TryGetProperty("orders", out JsonElement ordersArray) && ordersArray.ValueKind == JsonValueKind.Array)
                        {
                            int cantidadDeOrdenes = ordersArray.GetArrayLength();

                            // Condición de corte: página vacía
                            if (cantidadDeOrdenes == 0)
                            {
                                hayMasPaginas = false;
                                break;
                            }

                            // Procesamos los 10 resultados de ESTA página
                            foreach (JsonElement orden in ordersArray.EnumerateArray())
                            {
                                // Filtro 1: Mercado Envíos
                                string mlCarrier = orden.GetProperty("ml_carrier").GetString() ?? "";
                                if (!mlCarrier.Contains("MERCADO ENVÍOS")) continue;

                                // Filtro 2: Descartar cerradas viejas
                                string claseCss = "";
                                if (orden.TryGetProperty("__row_attributes", out JsonElement rowAttrs) && rowAttrs.TryGetProperty("class", out JsonElement classProp))
                                {
                                    claseCss = classProp.GetString() ?? "";
                                }
                                if (claseCss == "all_pls_closed") continue;

                                string actionsHtml = orden.GetProperty("actions").GetString() ?? "";
                                string idOrden = ExtraerIdDeActions(actionsHtml);

                                // ¡Mágia de la opción 2!: Agregamos al ListBox de inmediato.
                                // El usuario ya lo ve en pantalla a los pocos segundos de iniciar.
                                App.Current.Dispatcher.Invoke(() =>
                                {
                                    OrdenesAbiertas.Add(new OrdenModel { Id = idOrden });
                                });

                                // Seteamos el ID en la cola para que la Tarea 2 empiece a morderlo
                                _colaIdsParaEnriquecer.Enqueue(idOrden);
                            }

                            int pagLogica = paginaActual;
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                TxtEstadoCarga.Text = $"Escaneando página {pagLogica}... ({OrdenesAbiertas.Count} órdenes válidas)";
                            });

                            paginaActual++; // Avanzamos a la siguiente página web
                        }
                        else
                        {
                            hayMasPaginas = false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Error en Tarea 1 (Pág {paginaActual}): {ex.Message}");
                    hayMasPaginas = false;
                }


                await Task.Delay(50);
            }

            App.Current.Dispatcher.Invoke(() =>
            {
                PanelProgresoCarga.Visibility = Visibility.Collapsed;
            });

            _descargadorCorriendo = false;
        }

        private async Task Tarea2_EnriquecerDatosEnFlujoAsync()
        {

            while (_descargadorCorriendo || !_colaIdsParaEnriquecer.IsEmpty)
            {

                if (_colaIdsParaEnriquecer.TryDequeue(out string id))
                {
                    try
                    {

                        string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={id}";
                        string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                        HtmlDocument doc = new HtmlDocument();
                        doc.LoadHtml(htmlContent);

                        var nodosArticulos = doc.DocumentNode.SelectNodes("//table[@id='widget']//tr[contains(@class,'even') or contains(@class,'odd')]/td[2]");

                        string articuloScrapeado = "Sin descripción";

                        if (nodosArticulos != null && nodosArticulos.Count > 0)
                        {
                            // Guardamos la descripción del primer ítem por si NO es una PC (comportamiento original)
                            articuloScrapeado = System.Net.WebUtility.HtmlDecode(nodosArticulos[0].InnerText.Trim());

                            // Banderas para el detector de PCs (necesitamos las 5 en true)
                            bool tieneMother = false;
                            bool tieneGabinete = false;
                            bool tieneRam = false;
                            bool tieneSolido = false;
                            bool tieneMicro = false;

                            // Recorremos TODOS los artículos de ESTA orden para buscar los componentes
                            if (nodosArticulos.Count >= 5)
                            {
                                foreach (var nodo in nodosArticulos)
                                {
                                    string nombreArticulo = System.Net.WebUtility.HtmlDecode(nodo.InnerText.Trim()).ToLower();

                                    if (nombreArticulo.Contains("mother") || nombreArticulo.Contains("placa madre")) tieneMother = true;
                                    else if (nombreArticulo.Contains("gabinete") || nombreArticulo.Contains("kit gabinete")) tieneGabinete = true;
                                    else if (nombreArticulo.Contains("memoria") || nombreArticulo.Contains("ram")) tieneRam = true;
                                    else if (nombreArticulo.Contains("ssd") || nombreArticulo.Contains("solido") || nombreArticulo.Contains("sólido")) tieneSolido = true;
                                    else if (nombreArticulo.Contains("intel") || nombreArticulo.Contains("amd") || nombreArticulo.Contains("microprocesador") || nombreArticulo.Contains("procesador")) tieneMicro = true;
                                }
                            }

                            // ¡ALERTA DE PC!: Si están los 5 componentes presentes, forzamos la descripción a "PC"
                            if (tieneMother && tieneGabinete && tieneRam && tieneSolido && tieneMicro)
                            {
                                articuloScrapeado = "PC";
                            }
                        }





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
                                etiquetaScrapeada = FormatearNombreEtiqueta(namePdf);
                            }
                        }


                        var ordenAModificar = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                        if (ordenAModificar != null)
                        {
                            ordenAModificar.Descripcion = articuloScrapeado;
                            ordenAModificar.Etiqueta = etiquetaScrapeada;
                        }
                    }
                    catch
                    {
                        var ordenFallida = OrdenesAbiertas.FirstOrDefault(o => o.Id == id);
                        if (ordenFallida != null)
                        {
                            ordenFallida.Etiqueta = "Error";
                            ordenFallida.Descripcion = "Detalle no disponible";
                        }
                    }


                    await Task.Delay(150);
                }
                else
                {

                    await Task.Delay(200);
                }
            }

            var copiaAbiertas = OrdenesAbiertas.ToList();

            await ClasificarYOrdenarTodoElBloqueAsync(copiaAbiertas);

            System.Diagnostics.Debug.WriteLine("Clasificación de categorías completada en segundo plano.");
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

        private async void LstCategorias_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is ListBox listBoxActivo && listBoxActivo.SelectedItem is OrdenModel ordenSeleccionada)
            {
                await _viewModel.BuscarOrden(ordenSeleccionada.Id, _webViewInicializado);
            }
        }

        private void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            OrdenModel ordenProcesada = _viewModel.RemoverOrdenDeTodasLasCategorias(_idOrdenMain);

            App.Current.Dispatcher.Invoke(() =>
            {
                if (ordenProcesada != null)
                {
                    OrdenesAbiertas.Remove(ordenProcesada);
                    OrdenesCerradas.Add(ordenProcesada);
                }
                else
                {
                    // Contingencia por si por algún motivo no estaba en las categorías
                    OrdenesCerradas.Add(new OrdenModel { Id = _idOrdenMain, Descripcion = "Orden Cerrada" });
                }
            });


            _idOrdenMain = null;
        }


        private void ConfirmSearchButton_Click(object sender, RoutedEventArgs e)
        {
            string criterio = TxtBuscarFiltro.Text.Trim().ToUpper();
            if (string.IsNullOrEmpty(criterio)) return;

            // Determinamos el tipo de búsqueda por la longitud
            bool esBusquedaPorEtiqueta = (criterio.Length == 4);

            OrdenModel ordenEncontrada = null;
            bool esAbierta = false;

            // 2. PRIMERA FASE: Buscar en la lista de Abiertas
            foreach (OrdenModel orden in LstAbiertas.Items)
            {
                if (esBusquedaPorEtiqueta)
                {
                    if (!string.IsNullOrEmpty(orden.Etiqueta) && orden.Etiqueta.EndsWith(criterio))
                    {
                        ordenEncontrada = orden;
                        esAbierta = true;
                        break;
                    }
                }
                else
                {
                    if (orden.Id.ToUpper().Contains(criterio))
                    {
                        ordenEncontrada = orden;
                        esAbierta = true;
                        break;
                    }
                }
            }

            // 3. SEGUNDA FASE: Si no apareció en abiertas, buscamos en Cerradas
            if (ordenEncontrada == null)
            {
                foreach (OrdenModel orden in LstCerradas.Items)
                {
                    if (esBusquedaPorEtiqueta)
                    {
                        if (!string.IsNullOrEmpty(orden.Etiqueta) && orden.Etiqueta.EndsWith(criterio))
                        {
                            ordenEncontrada = orden;
                            esAbierta = false;
                            break;
                        }
                    }
                    else
                    {
                        if (orden.Id.ToUpper().Contains(criterio))
                        {
                            ordenEncontrada = orden;
                            esAbierta = false;
                            break;
                        }
                    }
                }
            }

            // 4. ACCIÓN VISUAL INTELIGENTE
            if (ordenEncontrada != null)
            {
                if (esAbierta)
                {
                    // Operamos sobre el contenedor de Abiertas
                    if (!ExpAbiertas.IsExpanded) ExpAbiertas.IsExpanded = true;

                    LstAbiertas.SelectedItem = ordenEncontrada;

                    var listBoxItem = (ListBoxItem)LstAbiertas.ItemContainerGenerator.ContainerFromItem(ordenEncontrada);
                    listBoxItem?.Focus();

                    LstAbiertas.ScrollIntoView(ordenEncontrada);
                }
                else
                {
                    // Operamos sobre el contenedor de Cerradas (Asegurate de ponerle Name="ExpCerradas" en tu XAML)
                    if (!ExpCerradas.IsExpanded) ExpCerradas.IsExpanded = true;

                    LstCerradas.SelectedItem = ordenEncontrada;

                    var listBoxItem = (ListBoxItem)LstCerradas.ItemContainerGenerator.ContainerFromItem(ordenEncontrada);
                    listBoxItem?.Focus();

                    LstCerradas.ScrollIntoView(ordenEncontrada);
                }
            }
            else
            {
                string tipoFiltro = esBusquedaPorEtiqueta ? "últimos 4 dígitos de etiqueta" : "ID de orden";
                MessageBox.Show($"No se encontró ninguna orden (Abierta o Cerrada) que coincida con el {tipoFiltro}: '{criterio}'",
                                "Búsqueda sin resultados", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private async void TimerFlexEnVivo_Tick(object sender, EventArgs e)
        {
            // Detenemos el timer momentáneamente para que, si la consulta tarda un poquito,
            // no se dispare otra consulta encima de la anterior.
            _timerFlexEnVivo.Stop();

            string idTienda = ObtenerIdTiendaSeleccionada();

            // Doble check de seguridad: Solo actuamos si sigue seleccionado Flex
            if (idTienda == "999" || idTienda == "998")
            {
                int diasDescalce = (idTienda == "998") ? 1 : 0;

                try
                {
                    // Consultamos la planilla de Google
                    List<string> idsPlanilla = await ObtenerOrdenesFlexAbiertasAsync(idTienda);

                    foreach (string id in idsPlanilla)
                    {
                        // 💡 LA CLAVE: Verificamos si este ID ya existe en nuestra colección de la pantalla.
                        // Reemplazá 'o.Id' por la propiedad real de tu modelo si cambia.
                        bool yaEstaCargada = OrdenesAbiertas.Any(o => o.Id == id);

                        if (!yaEstaCargada)
                        {
                            // 1. Lo agregamos visualmente a la pantalla del operario en tiempo real
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                OrdenesAbiertas.Add(new OrdenModel { Id = id });
                            });

                            // 2. Lo metemos a la cola para que Tarea2 lo enriquezca con los datos de la BD
                            _colaIdsParaEnriquecer.Enqueue(id);
                        }
                    }

                    // Si se agregaron órdenes nuevas a la cola y Tarea2 no está corriendo, podrías reactivarla.
                    // (Esto depende de cómo controle tu Tarea2 el fin de la cola).

                    _ = Tarea2_EnriquecerDatosEnFlujoAsync();
                }
                catch (Exception ex)
                {
                    // En el timer no clavamos un MessageBox molesto porque interrumpiría al operario.
                    // Simplemente lo registramos en la consola de depuración.
                    System.Diagnostics.Debug.WriteLine($"[Timer Flex] Error en vivo: {ex.Message}");
                }
            }

            // Volvemos a encender el reloj para la próxima vuelta
            if (idTienda == "999" || idTienda == "998")
            {
                _timerFlexEnVivo.Start();
            }
        }

    }
}