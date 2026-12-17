namespace Acars;

// Decides when to send a position report: every 10 s, or sooner once the aircraft
// has moved a nautical mile (keeps the track smooth when the sim runs faster than real time).
public class PositionPolicy
{
    public const double SecondsBetween = 10;
    public const double MilesBetween = 1.0;
    public const double MinSeconds = 2;

    double? lat, lon;
    DateTime? last;

    public void Reset() { lat = lon = null; last = null; }

    public void Mark(Telemetry t, DateTime now) { lat = t.Lat; lon = t.Lon; last = now; }

    public bool ShouldReport(Telemetry t, DateTime now)
    {
        if (last is not DateTime l || lat is not double la || lon is not double lo) return true;
        double waited = (now - l).TotalSeconds;
        if (waited >= SecondsBetween) return true;
        if (waited < MinSeconds) return false;
        double x = (t.Lon - lo) * Math.Cos(la * Math.PI / 180), y = t.Lat - la;
        return Math.Sqrt(x * x + y * y) * 60 >= MilesBetween;
    }
}
