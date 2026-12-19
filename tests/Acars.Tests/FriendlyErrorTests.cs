using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using Xunit;
namespace Acars.Tests;

public class FriendlyErrorTests
{
    static HttpRequestException Http(HttpStatusCode code, string body = "") =>
        new($"{(int)code} on user/bids: {body}", null, code);

    [Fact] public void Rejected_key_says_so() =>
        Assert.Contains("API key was rejected", FriendlyError.Describe(Http(HttpStatusCode.Unauthorized)));

    [Fact] public void Server_reason_is_passed_on() =>
        Assert.Contains("Aircraft not allowed",
            FriendlyError.Describe(Http(HttpStatusCode.UnprocessableEntity, "{\"error\":{\"message\":\"Aircraft not allowed\"}}")));

    [Fact] public void Server_error_is_not_blamed_on_the_pilot() =>
        Assert.Contains("airline's website had an error", FriendlyError.Describe(Http(HttpStatusCode.BadGateway)));

    [Fact] public void Unknown_host_points_at_the_address() =>
        Assert.Contains("Can't find that website",
            FriendlyError.Describe(new HttpRequestException("x", new SocketException((int)SocketError.HostNotFound))));

    [Fact] public void Html_instead_of_json_points_at_the_address() =>
        Assert.Contains("not with phpVMS data", FriendlyError.Describe(new JsonException("bad")));

    [Fact] public void Other_errors_keep_their_own_message() =>
        Assert.Equal("Simulator not found.", FriendlyError.Describe(new InvalidOperationException("Simulator not found.")));
}
