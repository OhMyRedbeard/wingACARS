using FSUIPC;
namespace Acars;

public record Telemetry(double Lat, double Lon, double AltFt, double AglFt, double GsKt,
    double Hdg, double VsFpm, double FuelLb, bool OnGround, bool Engines, bool Paused,
    double SimTdFpm = 0, string Raw = "", bool Ready = true);

public interface ISim { Telemetry? Read(); }

// MSFS via FSUIPC7, X-Plane via XPUIPC
public class FsuipcSim : ISim
{
    readonly Offset<long> lat = new(0x0560), lon = new(0x0568), alt = new(0x0570);
    readonly Offset<int> td = new(0x030C), ground = new(0x0020), gs = new(0x02B4), vs = new(0x02C8), fuel = new(0x126C);
    readonly Offset<uint> hdg = new(0x0580);
    readonly Offset<ushort> numEng = new(0x0AEC), onGround = new(0x0366), paused = new(0x0264),
        e1 = new(0x0894), e2 = new(0x092C), e3 = new(0x09C4), e4 = new(0x0A5C);
    bool open;
    readonly Offset<byte> rdy = new(0x3364);   // "ready to fly": 0 once a flight is loaded, non-zero while loading or in a menu

    // Only look at engines the aircraft has (X-Plane 11 reports phantom engines 3 and 4 as running)
    bool EnginesRunning()
    {
        int n = numEng.Value is >= 1 and <= 4 ? numEng.Value : 2;
        return new[] { e1.Value, e2.Value, e3.Value, e4.Value }.Take(n).Any(v => v != 0);
    }

    public Telemetry? Read()
    {
        try
        {
            if (!open) { FSUIPCConnection.Open(); open = true; }
            FSUIPCConnection.Process();
            double la = lat.Value * 90.0 / (10001750.0 * 4294967296.0);
            double lo = lon.Value * 360.0 / 18446744073709551616.0;
            if (Math.Abs(la) < 0.01 && Math.Abs(lo) < 0.01) return null;
            double m = alt.Value / 4294967296.0;
            return new(la, lo, m * 3.28084, (m - ground.Value / 256.0) * 3.28084,
                gs.Value / 65536.0 * 1.943844, hdg.Value * 360.0 / 4294967296.0,
                vs.Value / 256.0 * 196.8504, fuel.Value, onGround.Value == 1,
                EnginesRunning(), paused.Value != 0,
                td.Value / 256.0 * 196.8504, $"{e1.Value}/{e2.Value}/{e3.Value}/{e4.Value} n={numEng.Value} rdy={rdy.Value}", rdy.Value == 0);
        }
        catch (Exception) { FSUIPCConnection.Close(); open = false; return null; }
    }
}

// Scripted flight of about two minutes
public class DemoSim : ISim
{
    readonly DateTime start = DateTime.UtcNow;
    DateTime last = DateTime.UtcNow;
    double lat = 30.19, agl, fuel = 20000;

    public Telemetry Read()
    {
        var now = DateTime.UtcNow;
        double t = (now - start).TotalSeconds, dt = (now - last).TotalSeconds;
        last = now;
        double gs = t < 5 ? 0 : t < 20 ? 15 : t < 30 ? 15 + (t - 20) * 13 : t < 105 ? 250 : t < 125 ? 20 : 0;
        double vs = t < 30 ? 0 : t < 60 ? 2000 : t < 75 ? 0 : t < 100 ? -2200 : t < 105 ? -180 : 0;
        bool ground = t < 30 || t >= 105;
        agl = ground ? 0 : Math.Max(5, agl + vs * dt / 60);
        lat += gs * dt / 3600 / 60;
        if (t < 125) fuel -= dt * 3;
        return new(lat, -97.67, 500 + agl, agl, gs, 0, vs, fuel, ground, t < 128, false);
    }
}
