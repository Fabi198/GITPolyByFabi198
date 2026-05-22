using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;

namespace GITPolyByFabi198.Services
{
    public class LabelService
    {

        private readonly AuthService _authService = AuthService.Instance;


        public LabelService()
        {

        }




        public async Task<LabelResult> CargarEtiquetaOrdenAsync(string idOrden)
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
                            string urlDescargaEtiqueta = "https://git.gestionresellers.com.ar/modulos/sales_orders/so_check_out/" + aTag.GetAttributeValue("href", "");
                            string contenidoBoton = "";

                            Match match = Regex.Match(nombrePdf, @"\d+");

                            if (match.Success)
                            {
                                contenidoBoton = match.Value;
                            }
                            else
                            {
                                contenidoBoton = System.IO.Path.GetFileNameWithoutExtension(nombrePdf);
                            }

                            return new LabelResult
                            {
                                TieneEtiqueta = true,
                                NumeroEtiqueta = contenidoBoton,
                                UrlDescarga = urlDescargaEtiqueta
                            };
                        }
                    }
                    else
                    {
                        return new LabelResult
                        {
                            TieneEtiqueta = false,
                            NumeroEtiqueta = null,
                            UrlDescarga = null
                        };
                    }
                }
            }
            catch
            {
                return new LabelResult
                {
                    TieneEtiqueta = false,
                    NumeroEtiqueta = null,
                    UrlDescarga = null
                };
            }

            return new LabelResult
            {
                TieneEtiqueta = false,
                NumeroEtiqueta = null,
                UrlDescarga = null
            };
        }
    }

    public class LabelResult
    {
        public bool TieneEtiqueta { get; set; }
        public string NumeroEtiqueta { get; set; }
        public string UrlDescarga { get; set; }
    }
}
