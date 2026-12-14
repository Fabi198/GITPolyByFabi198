using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace GITPolyByFabi198.Interfaces
{
    public interface IAuthService
    {
        Task<bool> LoginAsync(string username, string password);
        bool HasSessionActive();
        void ResetSession();
        Task<string> GetHtmlPageAsync(string targetUrl, CancellationToken cancellationToken = default);
        Task<string> PostJsonFeederAsync(string targetUrl, Dictionary<string, string> parameters, CancellationToken cancellationToken = default);
        HttpClient GetHttpClient();
        CookieContainer GetCookieContainer();
    }
}