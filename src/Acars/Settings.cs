using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace Acars;

// Remembers the site URL, and optionally the API key encrypted with Windows DPAPI (this user, this PC only)
public class Settings
{
    public string Site { get; set; } = "https://";
    public string? Key { get; set; }
    public bool Light { get; set; }

    static readonly string FilePath = Path.Combine(
        AppInfo.DataDir, "settings.json");

    public static Settings Load()
    {
        try { return JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new(); }
        catch { return new(); }
    }

    public void Save(string site, string? key)
    {
        Site = site;
        Key = key == null ? null : Convert.ToBase64String(
            ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser));
        Write();
    }

    public static void SaveTheme(bool light)
    {
        var s = Load();
        s.Light = light;
        s.Write();
    }

    void Write()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
    }

    public string? GetKey()
    {
        try
        {
            return Key == null ? null : Encoding.UTF8.GetString(
                ProtectedData.Unprotect(Convert.FromBase64String(Key), null, DataProtectionScope.CurrentUser));
        }
        catch { return null; }
    }
}
