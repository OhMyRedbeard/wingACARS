using System.Text.Json;
using Xunit;
namespace Acars.Tests;

public class PositionJsonTests
{
    [Fact]
    public void Position_report_carries_the_fields_the_live_map_needs()
    {
        var json = JsonSerializer.Serialize(new Position("id1", 42.2, -83.3, 650, 9, 90, 5, 0, 20000,
            "2026-12-19T16:00:00Z", 1, "TXI", 3, "2026-12-19 16:00:00"));
        foreach (var key in new[] { "altitude_msl", "altitude_agl", "status", "distance", "created_at", "sim_time", "order" })
            Assert.Contains($"\"{key}\":", json);
        Assert.DoesNotContain("\"altitude\":", json);   // the server copies a single altitude into both columns
    }
}
