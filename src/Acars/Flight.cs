using System.IO;
using System.Text.Json;
namespace Acars;

// One position report, with the field names the phpVMS acars table uses
public record Position(string id, double lat, double lon, int altitude_msl, int altitude_agl, int heading, int gs, int vs, int fuel,
    string? sim_time = null, int order = 0, string? status = null, int distance = 0, string? created_at = null);

public class Flight
{
    public string PirepId { get; set; } = "";
    public string Site { get; set; } = "";
    public string Phase { get; set; } = "Boarding";
    public double Seconds { get; set; }
    public double Distance { get; set; }
    public double FuelUsed { get; set; }
    public double BlockFuel { get; set; }
    public int LandingRate { get; set; }
    public double? Lat { get; set; }
    public double? Lon { get; set; }
    public double? Fuel { get; set; }
    public int Seq { get; set; }
    public string? PendingStatus { get; set; }
    public DateTime? BlockOff { get; set; }
    public DateTime? BlockOn { get; set; }
    public DateTime? LastSeen { get; set; }
    public List<Position> Pending { get; set; } = new();

    double airborne, onGround, stopped, airborneRun;
    int touchVs, lastVs;
    double fuelFlat, candT;
    string? cand;

    // Returns true when the phase changes
    public bool Update(Telemetry t, double dt)
    {
        var before = Phase;
        if (t.Paused || Phase == "Arrived") return false;
        if (t.OnGround) airborneRun = 0;
        if (Lat is double a && Lon is double o)
        {
            double x = (t.Lon - o) * Math.Cos(a * Math.PI / 180), y = t.Lat - a;
            double nm = Math.Sqrt(x * x + y * y) * 60;
            if (nm < 5) Distance += nm;
        }
        if (Fuel is double f && f > t.FuelLb) { FuelUsed += f - t.FuelLb; fuelFlat = 0; } else fuelFlat += dt;
        Lat = t.Lat; Lon = t.Lon; Fuel = t.FuelLb;
        if (Phase != "Boarding") Seconds += dt;

        if (!t.OnGround)
        {
            airborne += dt; airborneRun += dt; onGround = 0; lastVs = (int)t.VsFpm;
            if (airborneRun >= 10) touchVs = 0;   // flying again: forget earlier ground contacts
            if (t.AglFt > 50)
            {
                // A new phase must hold for 15 s (2 s after takeoff) so it cannot flicker
                string want = t.VsFpm < -500 ? (t.AglFt < 3000 ? "Approach" : "Descent")
                    : t.VsFpm > 300 ? "Climb"
                    : Phase == "Approach" ? "Approach"
                    : t.AglFt > 900 ? "Cruise" : Phase;
                if (want == Phase) cand = null;
                else if (want != cand) { cand = want; candT = 0; }
                else if ((candT += dt) >= (Phase == "Takeoff" ? 2 : 15)) { Phase = want; cand = null; }
            }
        }
        else if (airborne > 10 && Phase != "Landed")
        {
            if (onGround == 0) touchVs = Math.Min(touchVs, lastVs);
            onGround += dt;
            if (onGround >= 5) { Phase = "Landed"; LandingRate = touchVs; }
        }
        else if (Phase == "Boarding" && t.GsKt > 3) { Phase = "Taxi"; BlockOff = DateTime.UtcNow; }
        else if (Phase == "Taxi" && t.GsKt > 40) Phase = "Takeoff";
        else if (Phase == "Takeoff" && t.GsKt < 25) Phase = "Taxi";

        // Engine flag stuck on (seen on X-Plane 11): treat 20 s of unchanged fuel as engines off
        stopped = Phase == "Landed" && t.GsKt < 1 && (!t.Engines || fuelFlat >= 20) ? stopped + dt : 0;
        if (stopped >= 10) { Phase = "Arrived"; BlockOn = DateTime.UtcNow; }
        return Phase != before;
    }

    public string Status => Phase switch
    {
        "Boarding" => "BST", "Taxi" => "TXI", "Takeoff" => "TOF", "Approach" => "TEN",
        "Landed" => "LAN", "Arrived" => "ARR", _ => "ENR"
    };

    static readonly string Dir = AppInfo.DataDir;
    static readonly string FilePath = Path.Combine(Dir, "flight.json");

    // After a crash: credit the time the app was closed if it was short (the sim was most likely still flying)
    public void Resume(DateTime nowUtc)
    {
        if (LastSeen is DateTime seen && Phase != "Boarding" && Phase != "Arrived")
        {
            double gap = (nowUtc - seen).TotalSeconds;
            if (gap > 0 && gap <= 600) Seconds += gap;
        }
        LastSeen = nowUtc;
    }

    public void Save()
    {
        LastSeen = DateTime.UtcNow;
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this));
        File.Move(FilePath + ".tmp", FilePath, true);
    }
    public static Flight? Load() =>
        File.Exists(FilePath) ? JsonSerializer.Deserialize<Flight>(File.ReadAllText(FilePath)) : null;
    public static void Delete() => File.Delete(FilePath);
}
