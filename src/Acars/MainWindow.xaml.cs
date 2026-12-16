using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Threading;
namespace Acars;

public record Bid(string Label, JsonNode? Flight);
public record Plane(string Label, int Id, int SubfleetId = -1);

public partial class MainWindow : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    Api? api; ISim? sim; Flight? flight;
    List<Plane> allPlanes = new();
    DateTime last, lastReport, lastSave;
    bool sending, demo, simOk;
    DateTime nextTry;
    int fails;
    DateTime lastSample;

    public MainWindow()
    {
        InitializeComponent();
        Log.Init();
        Bids.SelectionChanged += (_, _) => FilterFleet();
        Title = $"{AppInfo.Name} {AppInfo.Version}";
        var saved = Settings.Load();
        Site.Text = saved.Site;
        if (saved.GetKey() is string k) { Key.Password = k; Remember.IsChecked = true; }
        timer.Tick += async (_, _) => await Tick();
        _ = CheckUpdate();
    }

    async Task CheckUpdate()
    {
        try
        {
            if (await UpdateCheck.Latest() is { } u)
            {
                UpdateBtn.Content = $"Update available: {u.Tag}";
                UpdateBtn.Tag = u.Url;
                UpdateBtn.Visibility = Visibility.Visible;
            }
        }
        catch (Exception ex) { Log.Write("Update check failed: " + ex.Message); }
    }

    void Update_Click(object s, RoutedEventArgs e) =>
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo((string)UpdateBtn.Tag) { UseShellExecute = true });

    // Every button runs through here so errors reach the screen
    async Task Run(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex)
        {
            Log.Write("ERROR " + ex); Status.Text = ex.Message;
            if (flight != null && !timer.IsEnabled)   // a stopped timer means a cancel or submit failed
            {
                timer.Start(); CancelBtn.IsEnabled = true;
                SubmitBtn.IsEnabled = flight.Phase == "Arrived";
            }
        }
    }

    async void Connect_Click(object s, RoutedEventArgs e)
    {
        ConnectBtn.IsEnabled = false;
        await Run(ConnectCore);
        if (flight == null) ConnectBtn.IsEnabled = true;
    }

    // Only offer aircraft types the selected bid allows (all of them if the bid does not say)
    void FilterFleet()
    {
        if (demo || Bids.SelectedItem is not Bid bid) return;
        var allowed = (bid.Flight?["subfleets"] as JsonArray)?
            .Select(x => int.TryParse(x?["id"]?.ToString(), out var i) ? i : -1).Where(i => i >= 0).ToHashSet();
        var list = allowed is { Count: > 0 } ? allPlanes.Where(p => allowed.Contains(p.SubfleetId)).ToList() : allPlanes;
        Fleet.ItemsSource = list;
        Fleet.SelectedIndex = list.Count > 0 ? 0 : -1;
        if (list.Count == 0) Status.Text = "None of your aircraft are allowed on this bid.";
    }

    async Task ConnectCore()
    {
        demo = Demo.IsChecked == true;
        Log.Write($"Connect clicked. demo={demo} site={Site.Text}");
        if (demo)
        {
            Bids.ItemsSource = new[] { new Bid("DEMO1  KAUS > KDEM", null) };
            Fleet.ItemsSource = new[] { new Plane("Demo aircraft", 0) };
        }
        else
        {
            api = new Api(Site.Text, Key.Password);
            new Settings().Save(Site.Text, Remember.IsChecked == true ? Key.Password : null);
            var saved = Flight.Load();
            if (saved != null && saved.Site == Site.Text)
            {
                try   // is that PIREP still open on the server?
                {
                    var chk = await api.Send(HttpMethod.Get, $"pireps/{saved.PirepId}");
                    int.TryParse(chk?["data"]?["state"]?.ToString(), out var st);
                    if (st != 0 && st != 7)
                    {
                        Log.Write($"Saved flight already closed on the server (state {st}). Discarding it.");
                        Flight.Delete(); saved = null;
                    }
                }
                catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
                { Flight.Delete(); saved = null; }
                catch (Exception ex) { Log.Write("Could not check the saved flight: " + ex.Message); }
                if (saved != null && MessageBox.Show("Resume the unfinished flight?", "Recovery",
                        MessageBoxButton.YesNo) == MessageBoxResult.Yes) { saved.Resume(DateTime.UtcNow); Track(saved); return; }
            }
            var bids = await api.Send(HttpMethod.Get, "user/bids");
            Bids.ItemsSource = bids!["data"]!.AsArray().Select(b =>
            {
                var f = b!["flight"] ?? b;
                return new Bid($"{f["airline"]?["icao"]}{f["flight_number"]}  {f["dpt_airport_id"]} > {f["arr_airport_id"]}", f);
            }).ToList();
            var fleet = await api.Send(HttpMethod.Get, "user/fleet");
            allPlanes = fleet!["data"]!.AsArray().SelectMany(sub =>
            {
                int sid = int.TryParse(sub!["id"]?.ToString(), out var parsed) ? parsed : -1;
                return sub["aircraft"]!.AsArray().Select(a => new Plane($"{a!["registration"]}  {a["name"]}", (int)a["id"]!, sid));
            }).ToList();
        }
        Bids.SelectedIndex = 0;
        if (demo) Fleet.SelectedIndex = 0;
        StartBtn.IsEnabled = Bids.Items.Count > 0;
        Status.Text = Bids.Items.Count > 0 ? "Connected. Pick a bid and aircraft." : "No bids. Book one on the website.";
    }

    async void Start_Click(object s, RoutedEventArgs e) => await Run(async () =>
    {
        if (Bids.SelectedItem is not Bid bid || Fleet.SelectedItem is not Plane plane)
            throw new InvalidOperationException("Pick a bid and an aircraft.");
        sim = demo ? new DemoSim() : new FsuipcSim();
        var t = sim.Read() ?? throw new InvalidOperationException("Simulator not found. Check FSUIPC7 or XPUIPC.");
        if (!t.OnGround || t.GsKt > 1 || t.FuelLb <= 0)
            throw new InvalidOperationException("Start stopped on the ground with fuel loaded.");
        if (!demo) await CheckDeparture(bid.Flight!, t);
        Log.Write($"Start: bid={bid.Label} aircraft={plane.Label} lat={t.Lat:F4} lon={t.Lon:F4} fuel={t.FuelLb:F0} gs={t.GsKt:F1}");
        StartBtn.IsEnabled = false;
        var f = new Flight { Site = Site.Text, BlockFuel = t.FuelLb };
        if (!demo)
        {
            var b = bid.Flight!;
            try
            {
                var req = new Dictionary<string, object?>
                {
                    ["airline_id"] = (int)(b["airline_id"] ?? b["airline"]!["id"])!,
                    ["aircraft_id"] = plane.Id,
                    ["flight_id"] = b["id"]?.ToString(),
                    ["flight_number"] = b["flight_number"]!.ToString(),
                    ["dpt_airport_id"] = b["dpt_airport_id"]!.ToString(),
                    ["arr_airport_id"] = b["arr_airport_id"]!.ToString(),
                    ["block_fuel"] = (int)t.FuelLb,
                    ["source_name"] = AppInfo.SourceName
                };
                if (Num(b["level"]) is double lv) req["level"] = (int)lv;
                if (Num(b["distance"]) is double pd) req["planned_distance"] = Math.Round(pd, 1);
                if (Num(b["flight_time"]) is double pt) req["planned_flight_time"] = (int)pt;
                if (!string.IsNullOrWhiteSpace(b["route"]?.ToString())) req["route"] = b["route"]!.ToString();
                if (!string.IsNullOrWhiteSpace(b["flight_type"]?.ToString())) req["flight_type"] = b["flight_type"]!.ToString();
                var res = await api!.Send(HttpMethod.Post, "pireps/prefile", req);
                f.PirepId = res!["data"]!["id"]!.ToString();
            }
            catch { StartBtn.IsEnabled = true; throw; }
        }
        Track(f);
    });

    void Track(Flight f)
    {
        flight = f;
        sim ??= new FsuipcSim();
        if (!demo) f.Save();
        last = DateTime.UtcNow;
        StartBtn.IsEnabled = ConnectBtn.IsEnabled = false;
        CancelBtn.IsEnabled = true;
        Status.Text = "Tracking.";
        timer.Start();
    }

    async Task Tick()
    {
        if (flight is not { } f) return;
        var now = DateTime.UtcNow;
        double dt = Math.Min(1, (now - last).TotalSeconds);
        last = now;
        var t = sim!.Read();
        if (t == null)
        {
            if (simOk) Log.Write("Simulator connection LOST");
            simOk = false;
            Status.Text = "Simulator connection lost. Retrying."; return;
        }
        if (!simOk) Log.Write("Simulator connection OK");
        simOk = true;
        bool changed = f.Update(t, dt);
        Phase.Text = f.Phase;
        string snap = $"{f.Phase} alt={t.AltFt:F0} agl={t.AglFt:F0} gs={t.GsKt:F0} vs={t.VsFpm:F0} fuel={t.FuelLb:F0} " +
                      $"gnd={t.OnGround} eng={t.Engines} pause={t.Paused} lat={t.Lat:F4} lon={t.Lon:F4} " +
                      $"dist={f.Distance:F1} time={f.Seconds:F0} pending={f.Pending.Count} raw={t.Raw}";
        if (changed) Log.Write("PHASE CHANGE -> " + snap);
        if (changed && f.Phase == "Landed") Log.Write($"TOUCHDOWN ours={f.LandingRate} fpm, sim offset 0x030C={t.SimTdFpm:F0} fpm");
        else if ((now - lastSample).TotalSeconds >= 5) { lastSample = now; Log.Write("sample " + snap); }
        Data.Text = $"ALT {t.AltFt,7:N0} ft   GS {t.GsKt,4:N0} kt   HDG {t.Hdg:000}\n" +
                    $"LAT {t.Lat,9:F4}   LON {t.Lon,10:F4}\n" +
                    $"FUEL {t.FuelLb,6:N0} lb   TIME {TimeSpan.FromSeconds(f.Seconds):hh\\:mm\\:ss}\n" +
                    $"DIST {f.Distance:N1} nm   LANDING {(f.LandingRate < 0 ? f.LandingRate + " fpm" : "--")}";
        SubmitBtn.IsEnabled = f.Phase == "Arrived";
        if (demo) return;

        if (changed || (f.Phase != "Arrived" && (now - lastReport).TotalSeconds >= 10))
        {
            lastReport = now;
            f.Pending.Add(new(NewId(), t.Lat, t.Lon, (int)Math.Round(t.AltFt),
                (int)t.Hdg, (int)t.GsKt, (int)t.VsFpm, (int)t.FuelLb,
                now.ToString("yyyy-MM-ddTHH:mm:ssZ"), ++f.Seq));
        }
        if (changed || (now - lastSave).TotalSeconds >= 5) { lastSave = now; f.Save(); }
        if (changed) f.PendingStatus = f.Status;
        if (!sending && now >= nextTry && (f.Pending.Count > 0 || f.PendingStatus != null))
        {
            sending = true;
            await Run(() => Sync(f));
            sending = false;
        }
    }

    // Sends everything queued. If the server is unreachable, keep the data and retry with backoff.
    async Task Sync(Flight f)
    {
        try
        {
            while (f.Pending.Count > 0) await Flush(f);
            if (f.PendingStatus != null)
            {
                await api!.Send(HttpMethod.Post, $"pireps/{f.PirepId}/update", new { status = f.PendingStatus });
                f.PendingStatus = null;
            }
            if (fails > 0) Log.Write("Server reachable again");
            fails = 0;
            Status.Text = "Tracking. Server up to date.";
        }
        catch (Exception ex) when (Api.Retryable(ex))
        {
            fails++;
            double wait = Math.Min(60, 5 * Math.Pow(2, fails - 1)) * (0.8 + Random.Shared.NextDouble() * 0.4);
            nextTry = DateTime.UtcNow.AddSeconds(wait);
            Log.Write($"Server unreachable ({ex.Message}). {f.Pending.Count} queued, retry in {wait:F0}s");
            Status.Text = $"Server unreachable. {f.Pending.Count} reports queued, retrying.";
        }
        catch (HttpRequestException ex)
        {
            Log.Write("Server rejected an update, dropping it: " + ex.Message);
            f.Pending.Clear(); f.PendingStatus = null;
            Status.Text = "Server rejected an update: " + ex.Message;
        }
    }

    static double? Dbl(JsonNode? n) =>
        double.TryParse(n?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    // Refuse to start far from the departure airport (skipped if the lookup fails)
    async Task CheckDeparture(JsonNode b, Telemetry t)
    {
        string icao = b["dpt_airport_id"]!.ToString();
        double nm;
        try
        {
            var ap = await api!.Send(HttpMethod.Get, $"airports/{icao}");
            double la = Dbl(ap?["data"]?["lat"])!.Value, lo = Dbl(ap?["data"]?["lon"])!.Value;
            nm = Math.Sqrt(Math.Pow((t.Lon - lo) * Math.Cos(la * Math.PI / 180), 2) + Math.Pow(t.Lat - la, 2)) * 60;
        }
        catch (Exception ex) { Log.Write("Departure check skipped: " + ex.Message); return; }
        Log.Write($"Departure check: {nm:F1} nm from {icao}");
        if (nm > 5) throw new InvalidOperationException($"You are {nm:F0} nm from {icao}. Move to the departure airport first.");
    }

    async Task Flush(Flight f)
    {
        var batch = f.Pending.Take(50).ToList();
        if (batch.Count == 0) return;
        await api!.Send(HttpMethod.Post, $"pireps/{f.PirepId}/acars/position", new { positions = batch });
        f.Pending.RemoveAll(batch.Contains);
    }

    async void Submit_Click(object s, RoutedEventArgs e) => await Run(async () =>
    {
        var f = flight!;
        Log.Write($"Submit: time={f.Seconds:F0}s dist={f.Distance:F1} fuelUsed={f.FuelUsed:F0} landing={f.LandingRate}");
        SubmitBtn.IsEnabled = CancelBtn.IsEnabled = false;
        timer.Stop();
        while (sending) await Task.Delay(50);   // let an in-flight position report finish
        if (!demo)
        {
            while (f.Pending.Count > 0) await Flush(f);
            var fileBody = new
            {
                flight_time = (int)Math.Round(f.Seconds / 60),
                fuel_used = (int)f.FuelUsed,
                block_fuel = (int)f.BlockFuel,
                block_off_time = f.BlockOff?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                block_on_time = f.BlockOn?.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                distance = Math.Round(f.Distance, 1),
                landing_rate = f.LandingRate < 0 ? f.LandingRate : (int?)null,
                source_name = AppInfo.SourceName
            };
            try { await api!.Send(HttpMethod.Post, $"pireps/{f.PirepId}/file", fileBody); }
            catch (Exception ex) when (Api.Retryable(ex))
            {
                // No answer: did the server receive it anyway? Never file twice.
                Log.Write("File call outcome unknown, checking the PIREP: " + ex.Message);
                var r = await api!.Send(HttpMethod.Get, $"pireps/{f.PirepId}");
                if (!int.TryParse(r?["data"]?["state"]?.ToString(), out var st) || st is not (1 or 2 or 6)) throw;
                Log.Write($"Server already has the PIREP (state {st})");
            }
        }
        End(demo ? "Demo complete. Nothing was sent." : "PIREP filed.");
    });

    async void Cancel_Click(object s, RoutedEventArgs e) => await Run(async () =>
    {
        if (MessageBox.Show("Cancel this flight?", "Cancel", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        CancelBtn.IsEnabled = SubmitBtn.IsEnabled = false;
        timer.Stop();
        while (sending) await Task.Delay(50);
        if (!demo) await api!.Send(HttpMethod.Delete, $"pireps/{flight!.PirepId}/cancel");
        End("Flight cancelled.");
    });

    // 16 chars like before, but starts with the time in ms so ids sort in flight order
    static string NewId() =>
        DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString("x11") + Guid.NewGuid().ToString("N")[..5];

    static double? Num(JsonNode? n)
    {
        if (n is JsonObject o) n = o["nmi"];   // distances come as {mi, km, nmi}
        return n != null && double.TryParse(n.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : null;
    }

    void OpenLogs_Click(object s, RoutedEventArgs e) =>
        System.Diagnostics.Process.Start("explorer.exe", Log.Folder);

    void End(string message)
    {
        Log.Write("END: " + message);
        timer.Stop();
        if (!demo) Flight.Delete();
        flight = null; sim = null;
        SubmitBtn.IsEnabled = CancelBtn.IsEnabled = StartBtn.IsEnabled = false;
        ConnectBtn.IsEnabled = true;
        Phase.Text = "Not tracking";
        Status.Text = message;
    }
}
