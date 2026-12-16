using Xunit;
namespace Acars.Tests;

// Built-up situations at 5 samples per second.
public class ScenarioTests
{
    static Telemetry T(double agl = 0, double gs = 0, double vs = 0, bool gnd = true) =>
        new(42.2, -83.3, agl + 650, agl, gs, 0, vs, 20000, gnd, true, false);

    static void Air(Flight f, double seconds, double vs, double agl = 500)
    {
        for (double t = 0; t < seconds; t += 0.2) f.Update(T(agl, 130, vs, gnd: false), 0.2);
    }

    static void Ground(Flight f, double seconds)
    {
        for (double t = 0; t < seconds; t += 0.2) f.Update(T(0, 100), 0.2);
    }

    [Fact]
    public void Bounced_landing_files_the_hardest_contact()
    {
        var f = new Flight();
        Air(f, 30, -700);
        f.Update(T(5, 120, -750, gnd: false), 0.2);   // last airborne sample before the first contact
        f.Update(T(0, 120), 0.2);                      // first touchdown
        Air(f, 2, 200, agl: 20);                       // bounce, airborne for only 2 s
        Ground(f, 6);                                  // second touchdown, settles
        Assert.Equal("Landed", f.Phase);
        Assert.Equal(-750, f.LandingRate);
    }

    [Fact]
    public void Earlier_touch_and_go_does_not_taint_the_final_landing_rate()
    {
        var f = new Flight();
        Air(f, 30, -400);
        f.Update(T(5, 120, -400, gnd: false), 0.2);
        Ground(f, 6);
        Assert.Equal("Landed", f.Phase);
        Assert.Equal(-400, f.LandingRate);

        Air(f, 25, 1500, agl: 300);                    // take off again and climb away
        Air(f, 30, -200);
        f.Update(T(5, 120, -150, gnd: false), 0.2);
        Ground(f, 6);
        Assert.Equal("Landed", f.Phase);
        Assert.Equal(-150, f.LandingRate);
    }

    static readonly DateTime T0 = new(2026, 12, 15, 1, 44, 0, DateTimeKind.Utc);

    [Fact]
    public void Short_gap_while_the_app_was_closed_is_credited()
    {
        var f = new Flight { Phase = "Cruise", Seconds = 100, LastSeen = T0 };
        f.Resume(T0.AddSeconds(120));
        Assert.Equal(220, f.Seconds, 3);
    }

    [Fact]
    public void Gap_longer_than_ten_minutes_is_not_credited()
    {
        var f = new Flight { Phase = "Cruise", Seconds = 100, LastSeen = T0 };
        f.Resume(T0.AddSeconds(700));
        Assert.Equal(100, f.Seconds, 3);
    }

    [Fact]
    public void Gap_before_the_flight_has_started_is_not_credited()
    {
        var f = new Flight { Phase = "Boarding", Seconds = 0, LastSeen = T0 };
        f.Resume(T0.AddSeconds(120));
        Assert.Equal(0, f.Seconds, 3);
    }
}
