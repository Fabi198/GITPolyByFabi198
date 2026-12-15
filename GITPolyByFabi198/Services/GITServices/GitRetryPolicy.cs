using System;
using System.Threading;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Services.GITServices
{
    internal static class GitRetryPolicy
    {
        public static async Task<T> EjecutarConReintentosInfinitosAsync<T>(
            Func<Task<T>> operacion,
            string contexto,
            Action<string> onReintento = null,
            CancellationToken cancellationToken = default)
        {
            int intento = 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                intento++;

                try
                {
                    return await operacion();
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    int esperaMs = Math.Min(1500 * intento, 5000);
                    System.Diagnostics.Debug.WriteLine($"[GIT REINTENTO #{intento}] {contexto}: {ex.Message} (esperando {esperaMs}ms)");
                    onReintento?.Invoke($"GIT sin respuesta ({contexto}) - Reintento #{intento}...");
                    await Task.Delay(esperaMs, cancellationToken);
                }
            }
        }

        public static async Task<T> EjecutarConReintentosLimitadosAsync<T>(
    Func<Task<T>> accion,
    string operacion,
    int maxReintentos = 3,
    int esperaBaseMs = 2000,
    CancellationToken cancellationToken = default)
        {
            int intento = 0;

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    return await accion();
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    intento++;
                    if (intento >= maxReintentos)
                    {
                        System.Diagnostics.Debug.WriteLine(
                            $"[GIT ABORTADO] {operacion}: se alcanzó el máximo de {maxReintentos} reintentos. Error: {ex.Message}");
                        throw;
                    }

                    int esperaMs = esperaBaseMs * intento;
                    System.Diagnostics.Debug.WriteLine(
                        $"[GIT REINTENTO #{intento}/{maxReintentos}] {operacion}: {ex.Message} (esperando {esperaMs}ms)");
                    await Task.Delay(esperaMs, cancellationToken);
                }
            }
        }
    }
}