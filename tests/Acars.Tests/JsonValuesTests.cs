using System.Text.Json.Nodes;
using Xunit;
namespace Acars.Tests;

public class JsonValuesTests
{
    [Fact] public void A_number_works() => Assert.Equal(7, JsonValues.Int(JsonNode.Parse("{\"id\":7}")!["id"], "id"));

    [Fact] public void A_number_sent_as_text_works() => Assert.Equal(7, JsonValues.Int(JsonNode.Parse("{\"id\":\"7\"}")!["id"], "id"));

    [Fact]
    public void A_missing_value_gives_a_clear_message()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => JsonValues.Int(JsonNode.Parse("{}")!["id"], "airline"));
        Assert.Contains("airline", ex.Message);
    }

    [Fact]
    public void A_conversion_failure_is_explained_to_the_pilot() =>
        Assert.Contains("form WingACARS didn't expect",
            FriendlyError.Describe(new InvalidOperationException("An element of type 'String' cannot be converted to a 'System.Int32'.")));
}
