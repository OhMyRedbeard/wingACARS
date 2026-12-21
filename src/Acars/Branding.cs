using System.Text.Json;
using System.Windows;
using System.Windows.Media;
namespace Acars;

public class BrandingInfo
{
    public string Name { get; set; } = "VINGAR";
    public string Tagline { get; set; } = "VIRTUAL AIRLINES  ACARS";
    public Dictionary<string, string> Colors { get; set; } = new();        // dark theme
    public Dictionary<string, string> LightColors { get; set; } = new();   // light theme
}

// Reads Branding/branding.json (compiled into the app) and turns it into the brushes the window uses.
public static class Branding
{
    public static BrandingInfo Current { get; private set; } = new();
    public static string? Error { get; private set; }
    public static bool IsLight { get; private set; }

    // json name, resource key, dark default, light default
    static readonly (string Json, string Key, string Dark, string Light)[] Map =
    {
        ("background", "Bg", "#3F3F5F", "#E9E9F0"), ("surface", "Surface", "#4A4A6C", "#FFFFFF"),
        ("border", "Border", "#5D5D82", "#CBCBDA"), ("field", "Field", "#34344E", "#F4F4F9"),
        ("text", "Text", "#FFFFFF", "#2E2E4A"), ("mutedText", "Muted", "#C9CCE0", "#5B5D7C"),
        ("accent", "Accent", "#0099E5", "#0099E5"), ("onAccent", "OnAccent", "#0B1A33", "#0B1A33"),
        ("highlight", "Highlight", "#77D0F8", "#0A74B0"), ("good", "Good", "#5BD39A", "#17794C"),
        ("warning", "Warn", "#F4B740", "#9A5B00"), ("idle", "Idle", "#9A9CB8", "#7A7C99"),
        ("logoBackground", "LogoBg", "#00000000", "#3F3F5F"),
    };

    static bool loaded;

    public static void Apply(ResourceDictionary resources, bool light)
    {
        if (!loaded)
        {
            loaded = true;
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
        }

        IsLight = light;
        var chosen = light ? Current.LightColors : Current.Colors;
        foreach (var (json, key, dark, lite) in Map)
        {
            string def = light ? lite : dark;
            string hex = chosen.TryGetValue(json, out var h) ? h : def;
            Color c;
            try { c = (Color)ColorConverter.ConvertFromString(hex); }
            catch { Error ??= $"Bad colour '{hex}' for {json}, using the default."; c = (Color)ColorConverter.ConvertFromString(def); }
            var brush = new SolidColorBrush(c);
            brush.Freeze();
            resources[key] = brush;
        }
    }
}
