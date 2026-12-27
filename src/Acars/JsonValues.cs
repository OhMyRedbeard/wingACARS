using System.Globalization;
using System.Text.Json.Nodes;
namespace Acars;

// Websites differ: the same id can arrive as a number (1) or as text ("1")
public static class JsonValues
{
    public static int Int(JsonNode? node, string what)
    {
        if (node != null && int.TryParse(node.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return v;
        throw new InvalidOperationException($"The website didn't send a usable {what}.");
    }
}
