using System.Globalization;
using Xunit;
namespace Acars.Tests;

// Replays flights recorded in real session logs (one sample every 5 s) through the flight logic.
public class ReplayTests
{
    record Row(double T, Telemetry Tel, int LiveTime, double LiveDist);

    static List<Row> Load(string name)
    {
        var rows = new List<Row>();
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".csv")).Skip(1))
        {
            var c = line.Split(',');
            double D(int i) => double.Parse(c[i], CultureInfo.InvariantCulture);
            rows.Add(new Row(D(0),
                new Telemetry(D(9), D(10), D(1), D(2), D(3), 0, D(4), D(5), c[6] == "1", c[7] == "1", c[8] == "1"),
                (int)D(11), D(12)));
        }
        return rows;
    }

    static Flight Replay(string name, List<Row> rows, List<string> phases, Action<Row, double, double>? each = null)
    {
        var f = new Flight();
        double? prev = null;
        foreach (var r in rows)
        {
            double dt = prev is null ? 0 : Math.Min(5, r.T - prev.Value);
            prev = r.T;
            double before = f.Seconds;
            if (f.Update(r.Tel, dt)) phases.Add(f.Phase);
            if (f.ReviewReason != null) { f.ConfirmReview(); phases.Add("Arrived"); }   // these recorded flights really ended
            each?.Invoke(r, before, f.Seconds);
        }
        return f;
    }

    static bool InOrder(List<string> have, params string[] want)
    {
        int i = 0;
        foreach (var p in have) if (i < want.Length && p == want[i]) i++;
        return i == want.Length;
    }

    [Theory]
    [InlineData("msfs2024_a")]
    [InlineData("msfs2024_b")]
    [InlineData("msfs2020")]
    [InlineData("xplane12")]
    [InlineData("xplane11_stuck_engine")]
    [InlineData("xplane11_rerun")]
    [InlineData("flight_a_pause_crash_outage")]
    [InlineData("flight_b_touch_go_goaround_bounce")]
    public void Flight_reaches_arrived_with_totals_close_to_the_live_run(string name)
    {
        var rows = Load(name);
        var phases = new List<string>();
        var f = Replay(name, rows, phases);
        var live = rows[^1];
        Assert.Equal("Arrived", f.Phase);
        Assert.True(InOrder(phases, "Taxi", "Takeoff", "Climb", "Approach", "Landed", "Arrived"), string.Join(">", phases));
        Assert.InRange(f.Seconds, live.LiveTime * 0.92 - 20, live.LiveTime * 1.02 + 20);
        Assert.InRange(f.Distance, live.LiveDist * 0.97, live.LiveDist * 1.03);
    }

    [Fact]
    public void Stuck_engine_flag_still_reaches_arrived_because_fuel_stops_burning()
    {
        var rows = Load("xplane11_stuck_engine");
        Assert.True(rows[^1].Tel.Engines);   // the sim kept saying "engines running"
        var f = Replay("xplane11_stuck_engine", rows, new List<string>());
        Assert.Equal("Arrived", f.Phase);
    }

    [Fact]
    public void Paused_samples_add_no_flight_time()
    {
        int paused = 0;
        Replay("flight_a_pause_crash_outage", Load("flight_a_pause_crash_outage"), new List<string>(), (r, before, after) =>
        {
            if (r.Tel.Paused) { paused++; Assert.Equal(before, after); }
        });
        Assert.True(paused > 20);
    }

    [Fact]
    public void Touch_and_go_and_go_around_stay_one_flight_with_two_landings()
    {
        var phases = new List<string>();
        var f = Replay("flight_b_touch_go_goaround_bounce", Load("flight_b_touch_go_goaround_bounce"), phases);
        Assert.Equal(2, phases.Count(p => p == "Landed"));
        Assert.True(InOrder(phases, "Landed", "Climb", "Approach", "Climb", "Approach", "Landed", "Arrived"), string.Join(">", phases));
        Assert.Equal("Arrived", f.Phase);
    }
}
