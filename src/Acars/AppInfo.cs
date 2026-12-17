using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
namespace Acars;

public static class AppInfo
{
    public const string Name = "WingACARS";
    public static readonly string Repo = "OhMyRedbeard/wingACARS";   // GitHub "owner/repo". Empty turns the update check off.

    public static readonly Version Version = new(
        typeof(AppInfo).Assembly.GetName().Version!.Major,
        typeof(AppInfo).Assembly.GetName().Version!.Minor,
        typeof(AppInfo).Assembly.GetName().Version!.Build);
    public static string SourceName => $"{Name} {Version}";   // stored on every PIREP (max 50 chars)
    public static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WingACARS");
}

// Tells the pilot a newer release exists. It never downloads or installs anything.
public static class UpdateCheck
{
    public static async Task<(string Tag, string Url)?> Latest()
    {
        if (AppInfo.Repo == "") return null;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"WingACARS/{AppInfo.Version}");
        using var res = await http.GetAsync($"https://api.github.com/repos/{AppInfo.Repo}/releases/latest");
        if (res.StatusCode == System.Net.HttpStatusCode.NotFound) return null;   // private repo or no release yet
        res.EnsureSuccessStatusCode();
        var j = JsonNode.Parse(await res.Content.ReadAsStringAsync());
        var tag = j?["tag_name"]?.ToString();
        var url = j?["html_url"]?.ToString();
        return url != null && Version.TryParse(tag?.TrimStart('v'), out var v) && v > AppInfo.Version ? (tag!, url) : null;
    }
}
