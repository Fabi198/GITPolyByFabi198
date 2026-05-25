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
                            if(intentos > 10) clearInterval(inter); // Aborta si pasa mucho tiempo
                        }}, 100);
                    }})();";
        }

        public static string scriptAutoSelection = @"
                        var cb = document.getElementById('auto_select');
                        if (cb) {
                            cb.checked = true; // Pasamos el IF de la función
                            auto_select();      // Disparamos el motor nativo del laburo
                        }
                    ";

        public static string scriptCerrarListaDeEmpaque = @"
                (function() {
                    var boton = document.querySelector('input[type=""submit""][value=""Close Packing List""]');
                    if (boton) {
                        boton.click();
                        return 'Click ejecutado';
                    }
                    return 'Botón no encontrado';
                })();";

    }
}
