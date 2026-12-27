using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace Acars;

// Turns exceptions into something a pilot can act on.
public static class FriendlyError
{
    public static string Describe(Exception ex)
    {
        switch (ex)
        {
            case UriFormatException:
                return "That doesn't look like a website address. It should look like https://va.example.com";
            case JsonException:
                return "The website answered, but not with phpVMS data. Check the address: it should be your airline's main website address.";
            case NullReferenceException or InvalidCastException:
                return "The website's answer wasn't what WingACARS expects. Check the address, and that the site runs phpVMS 7.";
            case TaskCanceledException:
                return "The website took too long to answer. Check your connection and try again.";
            case HttpRequestException h:
                return FromHttp(h);
            case InvalidOperationException when ex.Message.Contains("cannot be converted"):
                return "The website sent data in a form WingACARS didn't expect. Save a problem report from the settings menu and send it to your staff.";
            default:
                return ex.Message;
        }
    }

    static string FromHttp(HttpRequestException h)
    {
        string? server = ServerMessage(h.Message);
        switch (h.StatusCode)
        {
            case HttpStatusCode.Unauthorized:
                return "Your API key was rejected. Copy it again from your pilot profile page, and check the website address is for the right airline.";
            case HttpStatusCode.Forbidden:
                return server != null ? $"The website refused this: {server}" : "The website says you aren't allowed to do that. Your account may be pending or suspended.";
            case HttpStatusCode.NotFound:
                return "The website says that wasn't found. Use your airline's main website address, without anything added after it.";
            case HttpStatusCode.TooManyRequests:
                return "The website is limiting requests. Wait a minute and try again.";
            case HttpStatusCode.BadRequest or HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity:
                return server != null ? $"The website refused this: {server}" : "The website refused the request. Check the details and try again.";
            case >= HttpStatusCode.InternalServerError:
                return "The airline's website had an error. Try again in a minute; if it keeps happening, tell your airline's staff.";
        }
        var inner = h.InnerException;
        if (inner is SocketException s)
            return s.SocketErrorCode switch
            {
                SocketError.HostNotFound or SocketError.NoData => "Can't find that website. Check the address for typos, and your internet connection.",
                SocketError.ConnectionRefused => "The website refused the connection. Is it online?",
                _ => "Can't reach the website. Check your internet connection and the address."
            };
        if (inner is AuthenticationException || inner?.InnerException is AuthenticationException)
            return "The website's security certificate isn't trusted. Check the address is spelled right and starts with https.";
        return "Can't reach the website. Check your internet connection and the address.";
    }

    // phpVMS error bodies look like {"error":{"message":"..."}} or {"details":"..."}
    public static string? ServerMessage(string text)
    {
        int i = text.IndexOf('{');
        if (i < 0) return null;
        try
        {
            var j = JsonNode.Parse(text[i..]);
            return (j?["error"]?["message"] ?? j?["details"] ?? j?["message"] ?? j?["title"])?.ToString();
        }
        catch (JsonException) { return null; }
    }
}
