using System.Text.Json;
using System.Windows;
using System.Windows.Media;
namespace Acars;

public class BrandingInfo
{
    public string Name { get; set; } = "VINGAR";
    public string Tagline { get; set; } = "VIRTUAL AIRLINES  ACARS";
    public Dictionary<string, string> Colors { get; set; } = new();
}

// Reads Branding/branding.json (compiled into the app) and turns it into the brushes the window uses.
public static class Branding
{
    public static BrandingInfo Current { get; private set; } = new();
    public static string? Error { get; private set; }

    static readonly (string Json, string Key, string Default)[] Map =
    {
        ("background", "Bg", "#3F3F5F"), ("surface", "Surface", "#4A4A6C"), ("border", "Border", "#5D5D82"),
        ("field", "Field", "#34344E"), ("text", "Text", "#FFFFFF"), ("mutedText", "Muted", "#C9CCE0"),
        ("accent", "Accent", "#0099E5"), ("onAccent", "OnAccent", "#0B1A33"), ("highlight", "Highlight", "#77D0F8"),
        ("good", "Good", "#5BD39A"), ("warning", "Warn", "#F4B740"), ("idle", "Idle", "#9A9CB8"),
    };

    public static void Apply(ResourceDictionary resources)
    {
        try
        {
            var res = Application.GetResourceStream(new Uri("pack://application:,,,/Branding/branding.json"));
            if (res != null)
            {
                using var s = res.Stream;
                Current = JsonSerializer.Deserialize<BrandingInfo>(s, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
            }
        }
        catch (Exception ex) { Error = "branding.json could not be read, using defaults: " + ex.Message; }

        foreach (var (json, key, def) in Map)
        {
            string hex = Current.Colors.TryGetValue(json, out var h) ? h : def;
            Color c;
            try { c = (Color)ColorConverter.ConvertFromString(hex); }
            catch { Error ??= $"Bad colour '{hex}' for {json}, using the default."; c = (Color)ColorConverter.ConvertFromString(def); }
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            resources[key] = brush;
        }
    }
}
