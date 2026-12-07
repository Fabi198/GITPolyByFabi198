using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Moldes
{
    public static class JSInjectionModel
    {
        public static string scriptInyeccionCompleta(string userSeguro, string passSegura)
        {
            return $@"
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
                            if(intentos > 10) clearInterval(inter);
                        }}, 100);
                    }})();";
        }

        public const string ScriptFocusHistorial = @"
    (function() {
        const res = document.evaluate('/html/body/div[4]/form/table/tbody/tr[1]/td/input', document, null, XPathResult.FIRST_ORDERED_NODE_TYPE, null);
        const input = res.singleNodeValue;
        if (input) {
            input.focus();
            input.select();
        }
    })();";

        public const string ScriptHistorialYExtraerArticuloId = @"
    (function() {
        const res = document.evaluate('/html/body/div[4]/form/table/tbody/tr[1]/td/input', document, null, XPathResult.FIRST_ORDERED_NODE_TYPE, null);
        const input = res.singleNodeValue;
        if (input) {
            input.focus();
            input.select();
        }

        let articuloId = '';
        const celdas = document.querySelectorAll('td, th');
        for (let i = 0; i < celdas.length - 1; i++) {
            const texto = (celdas[i].innerText || '').trim().toLowerCase();
            if (texto === 'articulo id' || texto === 'artículo id') {
                articuloId = (celdas[i + 1].innerText || '').trim();
                break;
            }
        }
        return articuloId;
    })();";

        public const string ScriptInitVentaAlta = @"
    (function() {
        const getByXPath = (xp) => document.evaluate(xp, document, null, XPathResult.FIRST_ORDERED_NODE_TYPE, null).singleNodeValue;
        const inputCliente = document.getElementById('form_customer');
        if (inputCliente && !inputCliente.value) {
            inputCliente.value = '142';
            inputCliente.dispatchEvent(new Event('change', { bubbles: true }));
        }
        const tabArticulos = getByXPath('/html/body/div[4]/div[3]/ul/li[2]/a');
        if (tabArticulos) tabArticulos.click();

        const inputBuscar = document.getElementById('search_form_s');
        if (inputBuscar) inputBuscar.focus();
    })();";

        public const string ScriptFocusBuscarArticulo = "document.getElementById('search_form_s')?.focus();";

        public static string GenerarScriptBuscarStockPorId(string articuloId) => $@"
    (function() {{
        const getByXPath = (xp) => document.evaluate(xp, document, null, XPathResult.FIRST_ORDERED_NODE_TYPE, null).singleNodeValue;

        const inputCliente = document.getElementById('form_customer');
        if (inputCliente) {{
            inputCliente.value = '142';
            inputCliente.dispatchEvent(new Event('change', {{ bubbles: true }}));
            inputCliente.dispatchEvent(new Event('blur', {{ bubbles: true }}));
        }}

        const tabArticulos = getByXPath('/html/body/div[4]/div[3]/ul/li[2]/a');
        if (tabArticulos) tabArticulos.click();

        const selectTipo = document.getElementById('search_form_search_type');
        if (selectTipo) selectTipo.value = 'Item ID';

        const inputBuscar = document.getElementById('search_form_s');
        if (inputBuscar) {{
            inputBuscar.focus();
            inputBuscar.value = '{articuloId}';
        }}

        setTimeout(() => {{
            const btnBuscar = document.getElementById('search_form_submit');
            if (btnBuscar) btnBuscar.click();
        }}, 250);

        let intentosResultado = 0;
        const timerResultado = setInterval(() => {{
            intentosResultado++;
            const filaResultado = getByXPath('/html/body/div[4]/div[3]/div[2]/div[1]/table/tbody/tr/td[2]/div/div/table/tbody/tr');
            if (filaResultado && filaResultado.innerText.trim() !== '') {{
                clearInterval(timerResultado);
                filaResultado.click();

                let intentosStock = 0;
                const timerStock = setInterval(() => {{
                    intentosStock++;
                    const tabStocks = getByXPath('/html/body/div[4]/div[3]/div[2]/div[2]/div/div[3]/ul/li[2]/a');
                    if (tabStocks) {{
                        clearInterval(timerStock);
                        tabStocks.click();
                    }} else if (intentosStock > 30) {{
                        clearInterval(timerStock);
                    }}
                }}, 250);
            }} else if (intentosResultado > 30) {{
                clearInterval(timerResultado);
            }}
        }}, 250);
    }})();";

        public static string scriptAutoSelection = @"
                        var cb = document.getElementById('auto_select');
                        if (cb) {
                            cb.checked = true;
                            auto_select();
                        }
                    ";

        public static string scriptCerrarListaDeEmpaque = @"
                (function() {
                    // Anulamos el cartel nativo confirm() para que acepte automáticamente sin pedir Enter
                    window.confirm = function() { return true; };

                    var boton = document.querySelector('input[type=""submit""][value=""Close Packing List""]');
                    if (boton) {
                        boton.click();
                        return 'Click ejecutado';
                    }
                    return 'Botón no encontrado';
                })();";


    }
}