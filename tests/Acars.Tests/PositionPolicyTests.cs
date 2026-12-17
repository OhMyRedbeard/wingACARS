using Xunit;
namespace Acars.Tests;

public class PositionPolicyTests
{
    static readonly DateTime T0 = new(2026, 12, 17, 12, 0, 0, DateTimeKind.Utc);

    // Counts the reports sent over a stretch of flight, one sample every 0.2 s.
    static int Reports(double nmPerSecond, double seconds)
    {
        var policy = new PositionPolicy();
        int n = 0;
        for (double t = 0; t < seconds - 1e-9; t = Math.Round(t + 0.2, 1))
        {
            var tel = new Telemetry(42.0 + nmPerSecond * t / 60, -83.0, 3000, 3000, 0, 0, 0, 20000, false, true, false);
            var now = T0.AddSeconds(t);
            if (policy.ShouldReport(tel, now)) { policy.Mark(tel, now); n++; }
        }
        return n;
    }

    [Fact] public void Parked_aircraft_reports_every_ten_seconds() => Assert.Equal(3, Reports(0, 25));

    [Fact] public void Fast_sim_time_adds_reports_so_the_track_stays_smooth() => Assert.InRange(Reports(0.28, 20), 5, 7);

    [Fact] public void Normal_cruise_is_close_to_the_old_rate() => Assert.InRange(Reports(0.125, 20), 2, 3);
}
