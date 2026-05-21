using Docnet.Core;
using GITPolyByFabi198.Moldes;
using GITPolyByFabi198.Services;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Services;
using Google.Apis.Sheets.v4;
using Google.Apis.Sheets.v4.Data;
using HtmlAgilityPack;
using IronBarCode;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using UglyToad.PdfPig;
using ZXing;

namespace GITPolyByFabi198.Views
{
    /// <summary>
    /// Lógica de interacción para Orders.xaml
    /// </summary>
    public partial class Orders : Window
    {

        private readonly AuthService _authService;
        private readonly GoogleService _googleService = GoogleService.Instance;
        private string _urlDescargaEtiqueta = string.Empty;
        private bool _webViewInicializado = false;
        private string _idOrdenMain = "";
        private bool _descargadorCorriendo = false;
        private string _urlOrdenOriginal = null;
        private string _nombreEtiMain = "";
        private string _nombrePestanaFlex = "";
        private string _spreadsheetId = "1selrkU2goUZMMNvQvptRGogtxlDzYDxESmhbaOUgboU";
        private DispatcherTimer _timerFlexEnVivo;
        public ObservableCollection<OrdenModel> OrdenesAbiertas { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> OrdenesCerradas { get; set; } = new ObservableCollection<OrdenModel>();
        private ConcurrentQueue<string> _colaIdsParaEnriquecer = new ConcurrentQueue<string>();
        public ObservableCollection<OrdenModel> CatMonitores { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatImpresoras { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatSolidos { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMemorias { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMousesTeclados { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatRigidos { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatSdsExternos { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatPcs { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMiscelaneous { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatGabinetes { get; set; } = new ObservableCollection<OrdenModel>();
        public ObservableCollection<OrdenModel> CatMicros { get; set; } = new ObservableCollection<OrdenModel>();


        public Orders(AuthService authService)
        {
            InitializeComponent();

            _authService = authService;

            this.Loaded += Orders_Loaded;

            LstAbiertas.ItemsSource = OrdenesAbiertas;
            LstCerradas.ItemsSource = OrdenesCerradas;
            LstMonitores.ItemsSource = CatMonitores;
            LstImpresoras.ItemsSource = CatImpresoras;
            LstSolidos.ItemsSource = CatSolidos;
            LstMemorias.ItemsSource = CatMemorias;
            LstMousesTeclados.ItemsSource = CatMousesTeclados;
            LstRigidos.ItemsSource = CatRigidos;
            LstSdsExternos.ItemsSource = CatSdsExternos;
            LstPcs.ItemsSource = CatPcs;
            LstMiscelaneous.ItemsSource = CatMiscelaneous;
            LstGabinetes.ItemsSource = CatGabinetes;
            LstMicros.ItemsSource = CatMicros;

            _timerFlexEnVivo = new DispatcherTimer();
            _timerFlexEnVivo.Interval = TimeSpan.FromSeconds(15);
            _timerFlexEnVivo.Tick += TimerFlexEnVivo_Tick;
        }

        private async void Orders_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {

                await WebPreview.EnsureCoreWebView2Async(null);


                var cookies = _authService.GetCookieContainer().GetCookies(new Uri("https://git.gestionresellers.com.ar"));
                string sessionIdValue = "";
                foreach (Cookie c in cookies)
                {
                    if (c.Name == "session_id") { sessionIdValue = c.Value; break; }
                }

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
                string urlActual = WebPreview.Source.ToString();
                System.Diagnostics.Debug.WriteLine($"[RADAR URL] Cambio de dirección detectado a: {urlActual}");

                // Si la URL contiene la palabra login o auth, atacamos sin esperar a que termine de cargar
                if (urlActual.Contains("login") || urlActual.Contains("auth") || urlActual.Contains("sign_in"))
                {
                    System.Diagnostics.Debug.WriteLine("[RADAR URL] ¡PANTALLA DE LOGIN DETECTADA POR URL!");

                    // Esperamos un pestañeo mínimo para que el HTML base exista en memoria
                    await Task.Delay(200);

                    if (App.PerfilActivo != null)
                    {
                        System.Diagnostics.Debug.WriteLine($"[RADAR URL] Inyectando datos para: {App.PerfilActivo.Username}");

                        string userSeguro = App.PerfilActivo.Username;
                        string passSegura = App.PerfilActivo.Password;

                        // Modificación clave en JS: Usamos un intervalo para asegurarnos de clavar los datos 
                        // apenas los inputs aparezcan en el DOM del navegador
                        string scriptInyeccionRapida = $@"
                    (function() {{
                        var intentos = 0;
                        var inter = setInterval(function() {{
                            var userInput = document.getElementById('user_name');
                            var passInput = document.getElementById('password') || document.getElementById('user_password');
                            var btnLogin = document.querySelector('input[name=""login""]');
                            
                            if (userInput && passInput) {{
                                clearInterval(inter);
                                userInput.value = '{userSeguro}';
                                passInput.value = '{passSegura}';
                                if (btnLogin) {{
                                    btnLogin.click();
                                }} else if (userInput.form) {{
                                    userInput.form.submit();
                                }}
                            }}
                            intentos++;
                            if(intentos > 10) clearInterval(inter); // Aborta si pasa mucho tiempo
                        }}, 100);
                    }})();";

                        await WebPreview.CoreWebView2.ExecuteScriptAsync(scriptInyeccionRapida);
                    }
                }


                if (!urlActual.Contains("login") && !urlActual.Contains("auth") && _urlOrdenOriginal != null)
                {
                    // Verificamos que no estemos ya en la orden para evitar bucles
                    if (urlActual != _urlOrdenOriginal)
                    {
                        string urlDestino = _urlOrdenOriginal;
                        _urlOrdenOriginal = null; // Limpiamos la memoria inmediatamente para evitar loops

                        System.Diagnostics.Debug.WriteLine($"[TELETRANSPORTE] ¡Login superado! Redirigiendo a la orden original: {urlDestino}");

                        // Forzamos al WebView a saltar directo a la orden
                        WebPreview.CoreWebView2.Navigate(urlDestino);
                    }
                }
            };

            WebPreview.CoreWebView2.NavigationCompleted += async (s, args) =>
            {

                if (!args.IsSuccess) return;

                await Task.Delay(300);

                string urlActual = WebPreview.Source.ToString();
                System.Diagnostics.Debug.WriteLine($"[RADAR LOGIN JS] Resultado de urlActual: {urlActual}");


                if (urlActual.Contains("/sales_orders/so_check_out/so_check_out"))
                {
                    if (!string.IsNullOrEmpty(_idOrdenMain))
                    {
                        OrdenModel ordenProcesada = RemoverOrdenDeTodasLasCategorias(_idOrdenMain);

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
                    return;
                }

                WebPreview.Focus();
                if (WebPreview.CoreWebView2 != null)
                {

                    try
                    {
                        await WebPreview.CoreWebView2.ExecuteScriptAsync("if(document && document.body) document.body.focus();");
                    }
                    catch (Exception) { }
                }


                string scriptSimple = @"
                        var cb = document.getElementById('auto_select');
                        if (cb) {
                            cb.checked = true; // Pasamos el IF de la función
                            auto_select();      // Disparamos el motor nativo del laburo
                        }
                    ";

                try
                {
                    await WebPreview.CoreWebView2.ExecuteScriptAsync(scriptSimple);

                }
                catch (Exception jsEx)
                {
                    System.Diagnostics.Debug.WriteLine($"Error al inyectar JS en el WebView2: {jsEx.Message}");
                }

            };
        }


        private OrdenModel RemoverOrdenDeTodasLasCategorias(string idOrden)
        {

            var listasCategorias = new List<ObservableCollection<OrdenModel>> {
                CatMonitores, CatImpresoras, CatSolidos, CatMemorias,
                CatMousesTeclados, CatRigidos, CatSdsExternos, CatPcs,
                CatGabinetes, CatMicros, CatMiscelaneous
            };

            OrdenModel ordenEncontrada = null;


            App.Current.Dispatcher.Invoke(() =>
            {
                foreach (var lista in listasCategorias)
                {

                    var item = lista.FirstOrDefault(o => o.Id == idOrden);
                    if (item != null)
                    {
                        ordenEncontrada = item;
                        lista.Remove(item);
                        break;
                    }
                }
            });

            return ordenEncontrada;
        }

        private async Task ProcesarBusquedaDeOrdenAsync(string idOrden)
        {
            if (string.IsNullOrEmpty(idOrden) || !_webViewInicializado) return;

            this.Cursor = Cursors.Wait;
            await Task.Delay(1000);
            this.Cursor = Cursors.Arrow;

            try
            {

                _idOrdenMain = idOrden;


                string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";
                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);

                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);


                TxtTituloOrden.Text = $"Despacho de la Orden de Venta ID {idOrden}";
                TxtFechaOrden.Text = "Fecha: " + ExtractTdValue(doc, "Fecha");
                TxtClienteOrden.Text = "Cliente: " + ExtractTdValue(doc, "Cliente");
                TxtTransporteOrden.Text = "Transporte: " + ExtractTdValue(doc, "Transporte");
                TxtNotasOrden.Text = "Notas: " + ExtractTdValue(doc, "Notas");
                TxtNotasInternasOrden.Text = "Notas Internas:\n" + ExtractTdValue(doc, "Notas Internas");

                await CargarEtiquetaOrdenAsync(idOrden);


                OrderDetails.Visibility = Visibility.Visible;


                var ajaxNode = doc.DocumentNode.SelectSingleNode("//a[contains(@href, '/checkout?id=')]");
                if (ajaxNode != null)
                {
                    string urlAjaxCompleta = "https://git.gestionresellers.com.ar" + ajaxNode.GetAttributeValue("href", "");
                    _urlOrdenOriginal = urlAjaxCompleta;
                    WebPreview.CoreWebView2.Navigate(urlAjaxCompleta);
                }
                else
                {

                    WebPreview.CoreWebView2.Navigate(urlOrden);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar la orden {idOrden}: {ex.Message}");
            }
        }

        private async void LstCerradas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {

            if (LstCerradas.SelectedItem is OrdenModel ordenSeleccionada)
            {

                await ProcesarBusquedaDeOrdenAsync(ordenSeleccionada.Id);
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


                            Match match = Regex.Match(nombrePdf, @"\d+");

                            if (match.Success)
                            {
                                // Si encontró los números, el contenido del botón será solo "47110565923"
                                BtnEtiqueta.Content = match.Value;
                            }
                            else
                            {
                                // Por si las moscas el archivo no llega a tener números, le dejamos el nombre original limpio sin la extensión
                                BtnEtiqueta.Content = System.IO.Path.GetFileNameWithoutExtension(nombrePdf);
                            }
                            _nombreEtiMain = BtnEtiqueta.Content.ToString();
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

        private async void BtnEtiqueta_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_urlDescargaEtiqueta))
            {

                try
                {


                    // 3. Armamos la ruta automática a la carpeta "Descargas" del Windows actual
                    string carpetaDescargas = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                    string rutaCompletaPdf = System.IO.Path.Combine(carpetaDescargas, $"mercadoenvios_{_nombreEtiMain}.pdf");

                    // 4. Descargamos el PDF en silencio usando la URL original que ya tenías
                    bool descargaExitosa = await DescargarYGuardarPdfDesdeUrlAsync(_urlDescargaEtiqueta, rutaCompletaPdf);

                    if (descargaExitosa)
                    {
                        // 5. Examinamos el archivo físico para extraer el código QR oculto
                        string textoQr = ExtraerTextoDelQrDesdeArchivoFisico(rutaCompletaPdf);

                        if (!string.IsNullOrEmpty(textoQr))
                        {
                            // 6. ¡Éxito! Guardamos el QR en tu modelo o variable para los siguientes procesos
                            System.Diagnostics.Debug.WriteLine($"QR Extraído con éxito: {textoQr}");

                            // Escribirlo en la planilla de FLEX
                            try
                            {
                                // 1. Primero leemos toda la columna C usando el Service del Singleton
                                // Usamos el parámetro 'nombrePestana' que entra al método
                                string rangoLectura = $"'{_nombrePestanaFlex}'!C:C";

                                // 🌟 CAMBIO CLAVE: Usamos 'Service' (con mayúscula), que es la propiedad de nuestra clase
                                var requestLectura = _googleService.Service.Spreadsheets.Values.Get(_spreadsheetId, rangoLectura);
                                var responseLectura = await requestLectura.ExecuteAsync();
                                var filas = responseLectura.Values;

                                int numeroFilaEncontrada = -1;

                                // 2. Buscamos el ID de la orden en las filas devueltas
                                for (int i = 0; i < filas.Count; i++)
                                {
                                    if (filas[i].Count > 0 && filas[i][0]?.ToString().Trim() == _idOrdenMain.Trim())
                                    {
                                        // Las filas en los rangos de Google Sheets son base 1, por eso sumamos 1 al índice de C#
                                        numeroFilaEncontrada = i + 1;
                                        break;
                                    }
                                }

                                // Si no encontramos el número de orden en la columna C, salimos
                                if (numeroFilaEncontrada == -1)
                                {
                                    System.Diagnostics.Debug.WriteLine($"[Sheets] No se encontró el ID {_idOrdenMain} en la columna C.");
                                }

                                // 3. Ya sabemos la fila exacta. Ahora preparamos la escritura en la columna D de esa fila
                                string rangoEscritura = $"'{_nombrePestanaFlex}'!D{numeroFilaEncontrada}";

                                var listaValores = new List<IList<object>>
                                {
                                    new List<object> { textoQr } // El texto extraído del QR va acá
                                };

                                ValueRange body = new ValueRange
                                {
                                    Values = listaValores
                                };

                                // 4. Mandamos el Update a Google Sheets usando el Service del Singleton
                                // 🌟 CAMBIO CLAVE: Nuevamente apuntamos a 'Service'
                                var requestEscritura = _googleService.Service.Spreadsheets.Values.Update(body, _spreadsheetId, rangoEscritura);
                                requestEscritura.ValueInputOption = SpreadsheetsResource.ValuesResource.UpdateRequest.ValueInputOptionEnum.USERENTERED;

                                await requestEscritura.ExecuteAsync();

                                System.Diagnostics.Debug.WriteLine($"[Sheets] Columna D actualizada con éxito para la orden {_idOrdenMain} en la fila {numeroFilaEncontrada}");
                                
                            }
                            catch (Exception ex)
                            {
                                System.Diagnostics.Debug.WriteLine($"Error al escribir QR en Sheets: {ex.Message}");
                                
                            }
                        }
                        else
                        {
                            System.Diagnostics.Debug.WriteLine("Se descargó el PDF pero no se pudo leer ningún QR adentro.");
                        }
                    }
                    else
                    {
                        MessageBox.Show("No se pudo descargar la etiqueta. Revisá la conexión a internet.",
                                        "Error de Descarga", MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ocurrió un error al procesar la etiqueta: {ex.Message}",
                                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    // 7. Restauramos el cursor normal pase lo que pase
                    this.Cursor = Cursors.Arrow;
                }


                /*
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = _urlDescargaEtiqueta,
                    UseShellExecute = true
                });
                */
            }
        }

        private async Task<bool> DescargarYGuardarPdfDesdeUrlAsync(string url, string rutaGuardado)
        {
            try
            {
                // Al usar el _httpClient de esta clase, viaja con la cookie "session_id" adjunta
                var client = _authService.GetHttpClient();
                byte[] pdfBytes = await client.GetByteArrayAsync(_urlDescargaEtiqueta);
                await File.WriteAllBytesAsync(rutaGuardado, pdfBytes);

                // Escribe el archivo físicamente en la carpeta elegida
                await File.WriteAllBytesAsync(rutaGuardado, pdfBytes);
                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al descargar PDF con sesión: {ex.Message}");
                return false;
            }
        }

        public string ExtraerTextoDelQrDesdeArchivoFisico(string rutaPdf)
        {

            try
            {
                // 1. Usamos el lector de PDFs que instalaste por NuGet
                // (Si te sigue marcando error abajo, probá cambiar 'PdfBarcodeReader' por 'BarcodeReader')
                var pdfDocument = BarcodeReader.ReadPdf(rutaPdf);

                if (pdfDocument == null) return null;

                // 2. Iteramos sobre todos los códigos encontrados en el archivo
                foreach (var barcode in pdfDocument)
                {
                    // 3. Filtramos para que solo devuelva si es un código QR
                    // Nota: Si 'BarcodeWriter' te da error, podés usar: barcode.BarcodeType.ToString().Contains("QR")
                    if (barcode.BarcodeType == BarcodeEncoding.QRCode)
                    {
                        System.Diagnostics.Debug.WriteLine($"[Lector exitoso] Contenido del QR: {barcode.Text}");

                        // Cortamos el método acá y devolvemos el string original de Mercado Libre
                        return ConvertirJsonAlFormatoPistola(barcode.Text);
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[Error PdfBarcodeReader] Falló la lectura: {ex.Message}");
            }

            // Si no encontró ningún QR en la etiqueta, devuelve null
            return null;
            /*
            // PdfPig abre el archivo directamente desde el disco de forma eficiente
            using (PdfDocument document = PdfDocument.Open(rutaPdf))
            {
                UglyToad.PdfPig.Content.Page pagina = document.GetPage(1);
                var imagenes = pagina.GetImages().ToList();

                foreach (var pdfImagen in imagenes)
                {
                    try
                    {
                        byte[] bytesImagen = pdfImagen.RawMemory.ToArray();

                        using (MemoryStream ms = new MemoryStream(bytesImagen))
                        using (Bitmap bitmap = new Bitmap(ms))
                        {

                            var reader = new ZXing.BarcodeReader<Bitmap>(bmp => new ZXing.Windows.Compatibility.BitmapLuminanceSource(bmp))
                            {
                                AutoRotate = true,
                                Options = new ZXing.Common.DecodingOptions
                                {
                                    PossibleFormats = new[] { ZXing.BarcodeFormat.QR_CODE },
                                    TryHarder = true
                                }
                            };

                            Result resultado = reader.Decode(bitmap);
                            if (resultado != null) return resultado.Text;
                        }
                    }
                    catch
                    {
                        // Saltea logos de ML o firmas digitales que no se puedan renderizar
                    }
                }
            }
            return null; // Si no encontró ningún QR
            */
        }

        public string ConvertirJsonAlFormatoPistola(string jsonCrudoFromIron)
        {
            try
            {
                // Parsea el JSON que te devolvió el IronBarCode
                using (JsonDocument doc = JsonDocument.Parse(jsonCrudoFromIron))
                {
                    JsonElement root = doc.RootElement;

                    // Extraemos cada uno de los 4 campos clave del QR
                    string id = root.GetProperty("id").GetString();

                    // Ojo: sender_id a veces viene como número en el JSON, usamos GetRawText por las dudas
                    string senderId = root.GetProperty("sender_id").GetRawText();

                    string hashCode = root.GetProperty("hash_code").GetString();
                    string securityDigit = root.GetProperty("security_digit").GetString();

                    // 🌟 LA MAGIA: Armamos el string deformado calcando el comportamiento de la pistola:
                    // Reemplazamos los { } por [ ], las comillas por [ ], y los dos puntos por Ñ
                    string resultadoDeformado = $"id[Ñ[{id}[,[sender?id[Ñ{senderId},[hash?code[Ñ[{hashCode}[,[security?digit[Ñ[{securityDigit}[[*";

                    // Un último detalle: la pistola a veces cambia barras '/' por signos de exclamación o cosas raras.
                    // Si notás que el hash_code de la pistola tiene caracteres raros, se pueden reemplazar acá.
                    // Por lo que me mostraste, cambia las barras '/' por '¡' y los '=' por '¿'. Lo dejamos configurado:
                    resultadoDeformado = resultadoDeformado.Replace("/", "¡").Replace("=", "¿");

                    return resultadoDeformado;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al deformar el JSON: {ex.Message}");
                // Si algo falla, devolvemos el original para no perder el dato
                return jsonCrudoFromIron;
            }
        }

        private async void ConfirmSelectionButton_Click(object sender, RoutedEventArgs e)
        {
            string idTienda = ObtenerIdTiendaSeleccionada();
            if (string.IsNullOrEmpty(idTienda)) return;

            _timerFlexEnVivo.Stop();

            if (idTienda == "999" || idTienda == "998")
            {
                this.Cursor = Cursors.Wait;
                await Task.Delay(2000);
                this.Cursor = Cursors.Arrow;

                OrdenesAbiertas.Clear();
                _colaIdsParaEnriquecer = new ConcurrentQueue<string>();

                try
                {
                    // 4. Llamamos a la API de Google Sheets
                    List<string> idsFlex = await ObtenerOrdenesFlexAbiertasAsync(idTienda);

                    if (idsFlex.Count > 0)
                    {
                        foreach (string id in idsFlex)
                        {
                            // PASO A: Creamos el objeto visual en la lista de la interfaz 
                            // Usá el mismo modelo y propiedades que use tu Tarea1 tradicional
                            App.Current.Dispatcher.Invoke(() =>
                            {
                                OrdenesAbiertas.Add(new OrdenModel { Id = id });
                            });

                            // PASO B: Lo metemos en la cola para que la Tarea 2 sepa que tiene que procesarlo
                            _colaIdsParaEnriquecer.Enqueue(id);
                        }

                        // 5. Disparamos la Tarea 2 de siempre para que empiece a rellenar los datos en caliente
                        _ = Tarea2_EnriquecerDatosEnFlujoAsync();

                        _timerFlexEnVivo.Start();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error al conectar con Google Sheets: {ex.Message}",
                                    "Error de Conexión", MessageBoxButton.OK, MessageBoxImage.Error);
                }

            }
            else
            {

                _timerFlexEnVivo.Stop();

                // Bloqueo rápido de interfaz solo para la primera consulta masiva
                this.Cursor = Cursors.Wait;
                await Task.Delay(2000);
                this.Cursor = Cursors.Arrow;
                OrdenesAbiertas.Clear();
                _colaIdsParaEnriquecer = new ConcurrentQueue<string>();

                _ = Tarea1_DescargarYAgregarPaginasAsync(idTienda);
                _ = Tarea2_EnriquecerDatosEnFlujoAsync();

            }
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

                        //var nodoDescripcion = doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tbody//tr[contains(@class,'even') or contains(@class,'odd')][1]/td[2]") ??
                        //                      doc.DocumentNode.SelectSingleNode("//table[@id='widget']//tr[1]/td[2]");
                        //string articuloScrapeado = nodoDescripcion != null ? System.Net.WebUtility.HtmlDecode(nodoDescripcion.InnerText.Trim()) : "Sin descripción";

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

        private async Task<bool> VerificarSiOrdenSigueAbiertaAsync(string idOrden)
        {

            string urlOrden = $"https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/so_check_out?sales_order={idOrden}";

            try
            {

                string htmlContent = await _authService.GetHtmlPageAsync(urlOrden);


                if (string.IsNullOrEmpty(htmlContent) ||
                    htmlContent.Contains("Bienvenidos a GIT") ||
                    htmlContent.Contains("Lista de Ordenes de Venta"))
                {

                    return false;
                }


                HtmlDocument doc = new HtmlDocument();
                doc.LoadHtml(htmlContent);


                var nodoCerrado = doc.DocumentNode.SelectSingleNode("//td[contains(text(), 'Cerrado')]") ??
                                  doc.DocumentNode.SelectSingleNode("//span[contains(text(), 'Cerrada')]");

                if (nodoCerrado != null)
                {
                    return false;
                }


                var nodoProgreso = doc.DocumentNode.SelectSingleNode("//p[contains(text(), '0 lista(s) de empaque en progreso')]");
                if (nodoProgreso != null)
                {
                    return false;
                }


                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al verificar estado de orden {idOrden}: {ex.Message}");


                return false;
            }
        }

        private async Task VerificarYActualizarListasLuegoDeAccion(string idOrdenProcesada)
        {
            bool sigueAbierta = await VerificarSiOrdenSigueAbiertaAsync(idOrdenProcesada);

            if (!sigueAbierta)
            {

                var ordenCompleta = OrdenesAbiertas.FirstOrDefault(o => o.Id == idOrdenProcesada);

                if (ordenCompleta != null)
                {
                    OrdenesAbiertas.Remove(ordenCompleta);
                    OrdenesCerradas.Add(ordenCompleta);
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


        private async Task ClasificarYOrdenarTodoElBloqueAsync(List<OrdenModel> listaDeOrdenes)
        {
            // Corremos todo el procesamiento pesado en un hilo de fondo (segundo plano)
            await Task.Run(() =>
            {
                // 1. Creamos listas temporales para trabajar en memoria sin pisar la interfaz
                var tempMonitores = new List<OrdenModel>();
                var tempImpresoras = new List<OrdenModel>();
                var tempSolidos = new List<OrdenModel>();
                var tempMemorias = new List<OrdenModel>();
                var tempMousesTeclados = new List<OrdenModel>();
                var tempRigidos = new List<OrdenModel>();
                var tempSdsExternos = new List<OrdenModel>();
                var tempPcs = new List<OrdenModel>();
                var tempMiscelaneous = new List<OrdenModel>();
                var tempGabinetes = new List<OrdenModel>();
                var tempMicros = new List<OrdenModel>();

                // 2. Recorremos la lista que pasamos por parámetro y sumamos a la categoría
                foreach (var orden in listaDeOrdenes)
                {
                    if (string.IsNullOrEmpty(orden.Descripcion))
                    {
                        tempMiscelaneous.Add(orden);
                        continue;
                    }

                    string desc = orden.Descripcion.ToLower();

                    if (desc.Contains("mouse") || desc.Contains("teclado") || desc.Contains("kit teclado") || desc.Contains("auricular") || desc.Contains("webcam"))
                        tempMousesTeclados.Add(orden);
                    else if (desc.Contains("impresora") || desc.Contains("multifuncion"))
                        tempImpresoras.Add(orden);
                    else if (desc.Contains("ssd") || desc.Contains("solido") || desc.Contains("sólido"))
                        tempSolidos.Add(orden);
                    else if (desc.Contains("ddr4") || desc.Contains("ram") || desc.Contains("ddr5"))
                        tempMemorias.Add(orden);
                    else if (desc.Contains("monitor") || desc.Contains("tv") || desc.Contains("pantalla") || desc.Contains("televisor"))
                        tempMonitores.Add(orden);
                    else if (desc.Contains("gabinete"))
                        tempGabinetes.Add(orden);
                    else if (desc.Contains("micro ") || desc.Contains("micro procesador") || desc.Contains("amd") || desc.Contains("intel"))
                        tempMicros.Add(orden);
                    else if (desc.Contains("disco rigido") || desc.Contains("hdd") || desc.Contains("rígido"))
                        tempRigidos.Add(orden);
                    else if (desc.Contains("sd") || desc.Contains("micro sd") || desc.Contains("externo") || desc.Contains("pendrive"))
                        tempSdsExternos.Add(orden);
                    else if (desc.Contains("pc"))
                        tempPcs.Add(orden);
                    else
                        tempMiscelaneous.Add(orden);
                }

                // 3. Aplicamos el DOBLE CRITERIO DE ORDENAMIENTO a cada lista temporal
                // Primero por descripción alfabética, desempata por ID de orden (antigüedad)
                var ordMonitores = tempMonitores.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordImpresoras = tempImpresoras.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordSolidos = tempSolidos.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMemorias = tempMemorias.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMousesTeclados = tempMousesTeclados.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordRigidos = tempRigidos.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordSdsExternos = tempSdsExternos.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordPcs = tempPcs.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMiscelaneous = tempMiscelaneous.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordGabinetes = tempGabinetes.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();
                var ordMicros = tempMicros.OrderBy(o => o.Descripcion, StringComparer.OrdinalIgnoreCase).ThenBy(o => o.Id).ToList();

                // 4. Volcamos todo junto a las colecciones de la interfaz usando el Dispatcher
                App.Current.Dispatcher.Invoke(() =>
                {
                    ActualizarColeccion(CatMonitores, ordMonitores);
                    ActualizarColeccion(CatImpresoras, ordImpresoras);
                    ActualizarColeccion(CatSolidos, ordSolidos);
                    ActualizarColeccion(CatMemorias, ordMemorias);
                    ActualizarColeccion(CatMousesTeclados, ordMousesTeclados);
                    ActualizarColeccion(CatRigidos, ordRigidos);
                    ActualizarColeccion(CatSdsExternos, ordSdsExternos);
                    ActualizarColeccion(CatPcs, ordPcs);
                    ActualizarColeccion(CatMiscelaneous, ordMiscelaneous);
                    ActualizarColeccion(CatGabinetes, ordGabinetes);
                    ActualizarColeccion(CatMicros, ordMicros);
                });
            });
        }

        // Método auxiliar para limpiar y llenar las ObservableCollections sin romper el enlace de WPF
        private void ActualizarColeccion(ObservableCollection<OrdenModel> destino, List<OrdenModel> origen)
        {
            destino.Clear();
            foreach (var item in origen)
            {
                destino.Add(item);
            }
        }

        private async void LstCategorias_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            // El 'sender' es el ListBox que el usuario clickeó (Mouses, Micros, Gabinetes, etc.)
            if (sender is ListBox listBoxActivo && listBoxActivo.SelectedItem is OrdenModel ordenSeleccionada)
            {
                // Lanzamos el método core de búsqueda que ya teníamos mapeado con el WebView2
                await ProcesarBusquedaDeOrdenAsync(ordenSeleccionada.Id);
            }
        }

        private void BtnTest_Click(object sender, RoutedEventArgs e)
        {
            OrdenModel ordenProcesada = RemoverOrdenDeTodasLasCategorias(_idOrdenMain);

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