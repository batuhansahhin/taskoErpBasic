using System.Net;
using System.Net.Http.Headers;
using System.Text;

namespace Tasko.Infrastructure.Marketplaces;

internal static class MarketplaceHttp
{
    public static HttpRequestMessage Request(HttpMethod method, string url, HttpContent? content = null)
    {
        var request = new HttpRequestMessage(method, url) { Content = content };
        request.Headers.Accept.ParseAdd("application/json");
        return request;
    }

    public static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    public static void Basic(HttpRequestMessage request, string user, string password)
    {
        var token = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);
    }

    public static void UserAgent(HttpRequestMessage request, string agent)
    {
        request.Headers.TryAddWithoutValidation("User-Agent", agent);
    }

    public static async Task<string> ReadAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public static async Task<string> RequireOkAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        var body = await ReadAsync(response, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return body;
        }

        var detail = body.Length > 300 ? body[..300] : body;
        throw new InvalidOperationException($"Pazaryeri yanıtı {(int)response.StatusCode}: {detail}");
    }

    public static string Describe(HttpStatusCode status, string body)
    {
        var detail = string.IsNullOrWhiteSpace(body) ? status.ToString() : body.Length > 180 ? body[..180] : body;
        return $"HTTP {(int)status}: {detail}";
    }
}
