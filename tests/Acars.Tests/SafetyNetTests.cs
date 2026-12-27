using Xunit;
namespace Acars.Tests;

public class SafetyNetTests
{
    const double YipLat = 42.2379, YipLon = -83.5304;

    static Telemetry T(double lat, double lon, double agl = 0, double gs = 0, double vs = 0, bool gnd = true, bool eng = false, double fuel = 20000) =>
        new(lat, lon, agl + 650, agl, gs, 0, vs, fuel, gnd, eng, false);

    // Flies a short approach, touches down at the given rate, rolls out and stops with the engines off at (lat, lon)
    static Flight LandAndStop(double lat, double lon, int touchVs)
    {
        var f = new Flight { Phase = "Cruise", ArrLat = YipLat, ArrLon = YipLon, ArrIcao = "KYIP" };
        for (double s = 0; s < 30; s += 0.2) f.Update(T(lat, lon, 500, 130, -700, false, true), 0.2);
        f.Update(T(lat, lon, 5, 120, touchVs, false, true), 0.2);
        for (double s = 0; s < 6; s += 0.2) f.Update(T(lat, lon, 0, 100, 0, true, true), 0.2);
        for (double s = 0; s < 12; s += 0.2) f.Update(T(lat, lon, 0, 0, 0, true, false), 0.2);
        return f;
    }

    [Fact]
    public void Stopping_at_the_destination_arrives_normally()
    {
        var f = LandAndStop(YipLat, YipLon, -200);
        Assert.Equal("Arrived", f.Phase);
        Assert.Null(f.ReviewReason);
    }

    [Fact]
    public void Stopping_far_from_the_destination_waits_for_the_pilot()
    {
        var f = LandAndStop(30.0, -60.0, -200);   // the middle of the ocean
        Assert.Equal("Landed", f.Phase);
        Assert.Contains("from KYIP", f.ReviewReason);
        f.ConfirmReview();
        Assert.Equal("Arrived", f.Phase);
        Assert.Contains(f.Notes, n => n.Contains("confirmed"));
    }

    [Fact]
    public void A_crash_like_touchdown_asks_even_at_the_destination()
    {
        var f = LandAndStop(YipLat, YipLon, -1800);
        Assert.Equal("Landed", f.Phase);
        Assert.Contains("crash", f.ReviewReason);
    }

    [Fact]
    public void A_held_flight_counts_nothing()
    {
        var f = new Flight { Phase = "Cruise", Seconds = 100 };
        f.StartHold();
        for (double s = 0; s < 20; s += 0.2) f.Update(T(42.0, -83.0, 5000, 250, 0, false, true), 0.2);
        Assert.Equal(100, f.Seconds, 3);
        Assert.Equal("Cruise", f.Phase);
    }

    static Flight WithTrail()
    {
        var f = new Flight { Phase = "Cruise", Seconds = 3000, Distance = 300, FuelUsed = 4000 };
        f.Trail.Add(new TrailPoint(42.0, -83.0, 19000, 600, 60, 800, "Climb"));
        f.Trail.Add(new TrailPoint(43.0, -84.0, 17000, 1200, 120, 1900, "Cruise"));
        f.Trail.Add(new TrailPoint(44.0, -85.0, 15000, 1800, 180, 3000, "Cruise"));
        return f;
    }

    [Fact]
    public void A_reloaded_save_is_matched_to_the_right_point_and_the_totals_roll_back()
    {
        var f = WithTrail();
        f.StartHold();
        var t = T(43.01, -84.01, 8000, 250, 0, false, true, 17010);
        var (p, nm, _) = f.FindMatch(t);
        Assert.NotNull(p);
        Assert.Equal(1200, p!.Seconds);
        Assert.True(nm < 2);
        f.RollBackTo(p, t);
        Assert.Equal(1200, f.Seconds);
        Assert.Equal(120, f.Distance);
        Assert.Equal(1900, f.FuelUsed);
        Assert.False(f.Held);
        Assert.Equal(2, f.Trail.Count);
        Assert.Contains(f.Notes, n => n.Contains("rolled back"));
    }

    [Fact]
    public void A_position_that_fits_nowhere_is_not_matched()
    {
        var f = WithTrail();
        var (p, nm, _) = f.FindMatch(T(30.0, -60.0, 0, 0, 0, true, false, 20000));
        Assert.Null(p);
        Assert.True(nm > 100);
    }

    [Fact]
    public void A_flight_marked_arrived_by_mistake_can_be_reopened()
    {
        var f = WithTrail();
        f.Phase = "Arrived";
        f.BlockOn = DateTime.UtcNow;
        f.StartHold();
        var t = T(43.0, -84.0, 8000, 250, 0, false, true, 17000);
        f.RollBackTo(f.FindMatch(t).Point!, t);
        Assert.Equal("Cruise", f.Phase);
        Assert.Null(f.BlockOn);
        f.Update(T(43.0, -84.0, 8000, 250, 0, false, true, 16990), 0.2);   // tracking carries on
        Assert.True(f.Seconds > 1200);
    }
}
