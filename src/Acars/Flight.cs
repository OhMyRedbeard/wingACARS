using System.IO;
using System.Text.Json;
namespace Acars;

// One position report, with the field names the phpVMS acars table uses
public record Position(string id, double lat, double lon, int altitude_msl, int altitude_agl, int heading, int gs, int vs, int fuel,
    string? sim_time = null, int order = 0, string? status = null, int distance = 0, string? created_at = null);

// A saved point along the flight, used to find where a reloaded save fits
public record TrailPoint(double Lat, double Lon, double Fuel, double Seconds, double Distance, double FuelUsed, string Phase);

public class Flight
{
    public const double FarFromDestinationNm = 15;
    public const int HardTouchdownFpm = -1500;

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
    public double? ArrLat { get; set; }
    public double? ArrLon { get; set; }
    public string? ArrIcao { get; set; }
    public bool Held { get; set; }
    public string? ReviewReason { get; set; }   // set when the stop looks wrong and the pilot must decide
    public string? ReviewNote { get; set; }
    public List<string> Notes { get; set; } = new();
    public List<TrailPoint> Trail { get; set; } = new();
    public List<Position> Pending { get; set; } = new();

    double airborne, onGround, stopped, airborneRun;
    int touchVs, lastVs;
    double fuelFlat, candT;
    string? cand;
    DateTime? lastTrail;

    // Returns true when the phase changes
    public bool Update(Telemetry t, double dt)
    {
        var before = Phase;
        if (t.Paused || Held || Phase == "Arrived") return false;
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
        if (stopped >= 10 && ReviewReason == null)
        {
            Review(t);   // far from the destination, or a crash-like touchdown: ask before calling it an arrival
            if (ReviewReason == null) { Phase = "Arrived"; BlockOn = DateTime.UtcNow; }
        }
        return Phase != before;
    }

    public string Status => Phase switch
    {
        "Boarding" => "BST", "Taxi" => "TXI", "Takeoff" => "TOF", "Approach" => "TEN",
        "Landed" => "LAN", "Arrived" => "ARR", _ => "ENR"
    };

    static readonly string Dir = AppInfo.DataDir;
    static readonly string FilePath = Path.Combine(Dir, "flight.json");
    public static string JournalPath => FilePath;

    void Review(Telemetry t)
    {
        var reasons = new List<string>();
        var notes = new List<string>();
        if (ArrLat is double la && ArrLon is double lo)
        {
            double nm = Nm(t.Lat, t.Lon, la, lo);
            if (nm > FarFromDestinationNm)
            {
                string where = string.IsNullOrEmpty(ArrIcao) ? "your destination" : ArrIcao;
                reasons.Add($"You've stopped {nm:N0} nm from {where}.");
                notes.Add($"Stopped {nm:N0} nm from {where}; the pilot confirmed the flight was over.");
            }
        }
        if (LandingRate <= HardTouchdownFpm)
        {
            reasons.Add($"That touchdown was {LandingRate:N0} fpm, which looks like a crash.");
            notes.Add($"Hard touchdown ({LandingRate:N0} fpm); the pilot confirmed the flight was over.");
        }
        if (reasons.Count > 0) { ReviewReason = string.Join(" ", reasons); ReviewNote = string.Join(" ", notes); }
    }

    public void ConfirmReview()
    {
        if (ReviewNote != null) Notes.Add(ReviewNote);
        ReviewReason = ReviewNote = null;
        Phase = "Arrived";
        BlockOn = DateTime.UtcNow;
    }

    public void StartHold() { Held = true; ReviewReason = ReviewNote = null; }

    // Remember where the flight has been, every 30 seconds
    public void AddTrail(Telemetry t, DateTime now)
    {
        if (Held || Phase == "Boarding" || (lastTrail is DateTime l && (now - l).TotalSeconds < 30)) return;
        lastTrail = now;
        Trail.Add(new TrailPoint(t.Lat, t.Lon, t.FuelLb, Seconds, Distance, FuelUsed, Phase));
        if (Trail.Count > 2000) Trail.RemoveAt(0);
    }

    // The saved point that best fits where the sim put the aircraft after a reload (none if it fits nowhere)
    public (TrailPoint? Point, double Nm, double FuelDiff) FindMatch(Telemetry t)
    {
        TrailPoint? best = null;
        double bestScore = double.MaxValue, bestNm = 0, bestFuel = 0;
        foreach (var p in Trail)
        {
            double nm = Nm(t.Lat, t.Lon, p.Lat, p.Lon), fd = Math.Abs(t.FuelLb - p.Fuel);
            double score = nm + fd / 300;
            if (score < bestScore) { bestScore = score; best = p; bestNm = nm; bestFuel = fd; }
        }
        bool fits = best != null && bestNm <= 5 && bestFuel <= 1500;
        return (fits ? best : null, bestNm, bestFuel);
    }

    // Puts the totals back to a saved point, so the stretch that gets flown again is not counted twice
    public double RollBackTo(TrailPoint p, Telemetry t)
    {
        int i = Trail.IndexOf(p);
        if (i >= 0) Trail.RemoveRange(i + 1, Trail.Count - i - 1);
        double lostMinutes = (Seconds - p.Seconds) / 60;
        Seconds = p.Seconds; Distance = p.Distance; FuelUsed = p.FuelUsed;
        Phase = p.Phase;
        if (Phase != "Landed" && Phase != "Arrived") { LandingRate = 0; BlockOn = null; }
        Notes.Add($"Held and resumed; rolled back {lostMinutes:N0} min.");
        Reopen(t);
        return lostMinutes;
    }

    public void ResumeHere(Telemetry t)
    {
        if (Phase == "Arrived" || Phase == "Landed") { Phase = t.OnGround ? "Taxi" : "Cruise"; LandingRate = 0; BlockOn = null; }
        Notes.Add("Held and resumed at a new position (no rollback).");
        Reopen(t);
    }

    void Reopen(Telemetry t)
    {
        Held = false; ReviewReason = ReviewNote = null;
        Lat = t.Lat; Lon = t.Lon; Fuel = t.FuelLb;
        onGround = 0; stopped = 0; airborneRun = 0; touchVs = 0; fuelFlat = 0; cand = null; candT = 0;
        lastTrail = null;
    }

    // Great-circle distance in nautical miles
    static double Nm(double la1, double lo1, double la2, double lo2)
    {
        double r = Math.PI / 180, dLat = (la2 - la1) * r, dLon = (lo2 - lo1) * r;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(la1 * r) * Math.Cos(la2 * r) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * 3440.065 * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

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
