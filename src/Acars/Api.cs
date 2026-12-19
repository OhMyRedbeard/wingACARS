using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
namespace Acars;

public class Api
{
    readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(20) };

    // Worth retrying: no answer, a timeout, 429 or a server error. Anything else is a real rejection.
    public static bool Retryable(Exception ex) => ex is TaskCanceledException ||
        ex is HttpRequestException h && (h.StatusCode is null or System.Net.HttpStatusCode.TooManyRequests or >= System.Net.HttpStatusCode.InternalServerError);

    public Api(string site, string key)
    {
        var uri = new Uri(site.TrimEnd('/') + "/api/");
        bool local = uri.IsLoopback || uri.Host.EndsWith(".test") || uri.Host.EndsWith(".local");
        if (uri.Scheme != "https" && !local)
            throw new ArgumentException("The website address must start with https:// (plain http works only for local test sites).");
        http.BaseAddress = uri;
        http.DefaultRequestHeaders.Add("X-API-Key", key);
        http.DefaultRequestHeaders.Accept.ParseAdd("application/json");
    }

    public async Task<JsonNode?> Send(HttpMethod method, string path, object? body = null)
    {
        using var req = new HttpRequestMessage(method, path);
        string sent = "";
        if (body != null)
        {
            req.Content = JsonContent.Create(body);
            sent = System.Text.Json.JsonSerializer.Serialize(body);
            sent = " body=" + sent[..Math.Min(800, sent.Length)];
        }
        Log.Write($"> {method} {path}{sent}");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        HttpResponseMessage res;
        try { res = await http.SendAsync(req); }
        catch (Exception ex) { Log.Write($"< {path} FAILED after {sw.ElapsedMilliseconds} ms: {ex.GetType().Name} {ex.Message}"); throw; }
        using var _ = res;
        var text = await res.Content.ReadAsStringAsync();
        Log.Write($"< {(int)res.StatusCode} {path} {sw.ElapsedMilliseconds} ms, {text.Length} chars"
            + (res.IsSuccessStatusCode ? "" : " response=" + text[..Math.Min(500, text.Length)]));
        if (!res.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)res.StatusCode} on {path}: {text[..Math.Min(1000, text.Length)]}", null, res.StatusCode);
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }
}
