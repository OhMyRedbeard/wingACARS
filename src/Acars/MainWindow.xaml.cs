using System.Globalization;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
namespace Acars;

public record Bid(string Label, JsonNode? Flight, string Number = "", string Route = "");
public enum UiState { SignIn, Choose, Tracking, Hold, Arrived }
public record Plane(string Label, int Id, int SubfleetId = -1);

public partial class MainWindow : Window
{
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(200) };
    Api? api; ISim? sim; Flight? flight;
    List<Plane> allPlanes = new();
    DateTime last, lastSave;
    readonly PositionPolicy policy = new();
    bool sending, demo, simOk;
    DateTime nextTry;
    int fails;
    DateTime lastSample;
    UiState uiState;
    bool menuPaused;
    bool reviewing;
    DateTime lastBeat;
    readonly DispatcherTimer readyTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    double? depLat, depLon;
    string? depIcao;

    public MainWindow()
    {
        InitializeComponent();
        Log.Init();
        if (Branding.Error != null) Log.Write(Branding.Error);
        Bids.SelectionChanged += (_, _) => { FilterFleet(); if (Bids.SelectedItem is Bid b) _ = LoadDeparture(b); };
        BrandName.Text = Branding.Current.Name;
        BrandTag.Text = Branding.Current.Tagline;
        Title = $"{Branding.Current.Name} ACARS";
        FooterText.Text = $"Powered by WingACARS {AppInfo.Version}  |  Uses the FSUIPC Client DLL for .NET by Paul Henty";
        SetPill(SimDot, SimText, "Muted", "Sim idle");
        SetPill(SrvDot, SrvText, "Muted", "Signed out");
        ThemeMenu.IsChecked = Branding.IsLight;
        readyTimer.Tick += (_, _) => ReadyTick();
        var saved = Settings.Load();
        Site.Text = saved.Site;
        if (saved.GetKey() is string k) { Key.Password = k; Remember.IsChecked = true; }
        timer.Tick += async (_, _) => await Tick();
        _ = CheckUpdate();
        ShowState(UiState.SignIn);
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
    async Task Run(Func<Task> action, Action<string>? show = null)
    {
        try { await action(); }
        catch (Exception ex)
        {
            Log.Write("ERROR " + ex);
            string msg = FriendlyError.Describe(ex);
            Status.Text = msg;
            show?.Invoke(msg);
            if (flight != null && !timer.IsEnabled)   // a stopped timer means a cancel or submit failed
            {
                timer.Start(); CancelEnabled = true;
                SubmitBtn.IsEnabled = flight.Phase == "Arrived";
            }
        }
    }

    async void Connect_Click(object s, RoutedEventArgs e)
    {
        ConnectBtn.IsEnabled = false;
        ErrorCard.Visibility = Visibility.Collapsed;
        await Run(ConnectCore, msg =>
        {
            ErrorText.Text = msg;
            ErrorCard.Visibility = Visibility.Visible;
            Status.Text = "";
        });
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
        demo = DemoMenu.IsChecked;
        Log.Write($"Connect clicked. demo={demo} site={Site.Text}");
        if (demo)
        {
            Bids.ItemsSource = new[] { new Bid("DEMO1  KAUS > KDEM", null, "DEMO1", "KAUS to KDEM") };
            Fleet.ItemsSource = new[] { new Plane("Demo aircraft", 0) };
        }
        else
        {
            if (string.IsNullOrWhiteSpace(Site.Text)) throw new ArgumentException("Enter your airline's website address.");
            if (string.IsNullOrWhiteSpace(Key.Password)) throw new ArgumentException("Enter your API key. You can copy it from your pilot profile page.");
            string address = Site.Text.Trim();
            if (!address.Contains("://")) address = "https://" + address;   // forgive a missing https://
            Site.Text = address;
            api = new Api(Site.Text, Key.Password);
            Settings.Load().Save(Site.Text, Remember.IsChecked == true ? Key.Password : null);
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
            sim ??= new FsuipcSim();
            await LoadBids();
        }
        if (demo)
        {
            Bids.SelectedIndex = 0;
            NoBids.Visibility = Visibility.Collapsed;
            Fleet.SelectedIndex = 0;
            SetPill(SimDot, SimText, "Good", "Demo sim");
            SetPill(SrvDot, SrvText, "Muted", "Demo mode");
            Chk(ChkSim, true, "Demo"); Chk(ChkPark, true, "Demo"); Chk(ChkFuel, true, "Demo"); Chk(ChkDep, true, "Demo");
        }
        else SetPill(SrvDot, SrvText, "Good", "Server online");
        StartBtn.IsEnabled = demo && Bids.Items.Count > 0;   // for a real flight the checklist decides
        ShowState(UiState.Choose);
        if (demo) Status.Text = "Connected (demo). Pick a bid and an aircraft.";
    }

    // Fetches the pilot's bids and the aircraft they may fly. Used after signing in and by the Refresh buttons.
    async Task LoadBids()
    {
        string? previous = (Bids.SelectedItem as Bid)?.Flight?["id"]?.ToString();
        var bids = await api!.Send(HttpMethod.Get, "user/bids");
        var list = bids!["data"]!.AsArray().Select(b =>
        {
            var f = b!["flight"] ?? b;
            string num = $"{f["airline"]?["icao"]}{f["flight_number"]}";
            return new Bid($"{num}  {f["dpt_airport_id"]} > {f["arr_airport_id"]}", f, num, $"{f["dpt_airport_id"]} to {f["arr_airport_id"]}");
        }).ToList();
        var fleet = await api.Send(HttpMethod.Get, "user/fleet");
        allPlanes = fleet!["data"]!.AsArray().SelectMany(sub =>
        {
            int sid = int.TryParse(sub!["id"]?.ToString(), out var parsed) ? parsed : -1;
            return sub["aircraft"]!.AsArray().Select(a => new Plane($"{a!["registration"]}  {a["name"]}", JsonValues.Int(a["id"], "aircraft id"), sid));
        }).ToList();

        Bids.ItemsSource = list;
        NoBids.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (list.Count == 0) Fleet.ItemsSource = null;
        int keep = list.FindIndex(b => previous != null && b.Flight?["id"]?.ToString() == previous);
        Bids.SelectedIndex = list.Count == 0 ? -1 : Math.Max(keep, 0);
        Log.Write($"Loaded {list.Count} bids and {allPlanes.Count} aircraft.");
        Status.Text = list.Count > 0 ? "Pick a bid and an aircraft."
            : "You have no bids yet. Book a flight on your airline's website, then press Fetch bids.";
    }

    async void Refresh_Click(object s, RoutedEventArgs e)
    {
        if (demo || api == null) return;
        RefreshBtn.IsEnabled = FetchBtn.IsEnabled = false;
        Status.Text = "Fetching bids...";
        await Run(LoadBids);
        RefreshBtn.IsEnabled = FetchBtn.IsEnabled = true;
    }

    async void Start_Click(object s, RoutedEventArgs e) => await Run(async () =>
    {
        if (Bids.SelectedItem is not Bid bid || Fleet.SelectedItem is not Plane plane)
            throw new InvalidOperationException("Pick a bid and an aircraft.");
        sim = demo ? new DemoSim() : sim ?? new FsuipcSim();
        var t = sim.Read() ?? throw new InvalidOperationException("Simulator not found. Check FSUIPC7 or XPUIPC.");
        if (!t.Ready) throw new InvalidOperationException("Load a flight in the simulator first.");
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
                    ["airline_id"] = JsonValues.Int(b["airline_id"] ?? b["airline"]?["id"], "airline"),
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
            await LoadArrival(f, bid.Flight!);
        }
        Track(f);
    });

    void Track(Flight f)
    {
        flight = f;
        sim ??= new FsuipcSim();
        if (!demo) f.Save();
        last = DateTime.UtcNow;
        policy.Reset();
        StartBtn.IsEnabled = ConnectBtn.IsEnabled = false;
        CancelEnabled = true;
        Status.Text = "Tracking.";
        ShowState(f.Held ? UiState.Hold : UiState.Tracking);
        timer.Start();
    }

    async Task Tick()
    {
        if (flight is not { } f) return;
        var now = DateTime.UtcNow;
        double dt = Math.Min(1, (now - last).TotalSeconds);
        last = now;
        if (f.Held && !demo && !sending && (now - lastBeat).TotalSeconds >= 240)
        {
            // a quiet "still here" so the website does not treat a held flight as abandoned
            lastBeat = now; sending = true;
            await Run(() => api!.Send(HttpMethod.Post, $"pireps/{f.PirepId}/update", new { status = (f.Phase is "Arrived" or "Landed") ? "ENR" : f.Status }));
            sending = false;
        }
        var t = sim!.Read();
        if (t == null)
        {
            if (simOk) Log.Write("Simulator connection LOST");
            simOk = false;
            SetPill(SimDot, SimText, "Warn", "Sim not found");
            Status.Text = "Simulator connection lost. Retrying."; return;
        }
        if (!simOk) Log.Write("Simulator connection OK");
        simOk = true;
        if (!t.Ready)   // loading a flight or sitting in a menu: the numbers mean nothing, so do not use them
        {
            if (!menuPaused) Log.Write("No flight loaded in the simulator. Tracking paused.");
            menuPaused = true;
            SetPill(SimDot, SimText, "Warn", "No flight loaded");
            Status.Text = "The simulator is loading or in a menu. Tracking is paused.";
            return;
        }
        if (menuPaused) { menuPaused = false; Status.Text = "Tracking."; Log.Write("Flight loaded again. Tracking resumed."); }
        SetPill(SimDot, SimText, "Good", demo ? "Demo sim" : "Sim connected");
        if (f.Held)
        {
            HoldInfo.Text = $"A flight is loaded. Position {t.Lat:F2}, {t.Lon:F2}. Fuel {t.FuelLb:N0} lb.";
            if (!demo && (now - lastSave).TotalSeconds >= 5) { lastSave = now; f.Save(); }
            if (!demo && !sending && now >= nextTry && (f.Pending.Count > 0 || f.PendingStatus != null))
            {
                sending = true;
                await Run(() => Sync(f));
                sending = false;
            }
            return;
        }
        bool changed = f.Update(t, dt);
        UpdateTiles(f, t);
        f.AddTrail(t, now);
        if (f.ReviewReason != null && !reviewing)
        {
            reviewing = true;
            Review(f);
            reviewing = false;
            if (f.Held) return;
        }
        string snap = $"{f.Phase} alt={t.AltFt:F0} agl={t.AglFt:F0} gs={t.GsKt:F0} vs={t.VsFpm:F0} fuel={t.FuelLb:F0} " +
                      $"gnd={t.OnGround} eng={t.Engines} pause={t.Paused} lat={t.Lat:F4} lon={t.Lon:F4} " +
                      $"dist={f.Distance:F1} time={f.Seconds:F0} pending={f.Pending.Count} raw={t.Raw}";
        if (changed) Log.Write("PHASE CHANGE -> " + snap);
        if (changed && f.Phase == "Landed") Log.Write($"TOUCHDOWN ours={f.LandingRate} fpm, sim offset 0x030C={t.SimTdFpm:F0} fpm");
        else if ((now - lastSample).TotalSeconds >= 5) { lastSample = now; Log.Write("sample " + snap); }
        SubmitBtn.IsEnabled = f.Phase == "Arrived";
        if (demo) return;

        if (changed || (f.Phase != "Arrived" && policy.ShouldReport(t, now)))
        {
            policy.Mark(t, now);
            f.Pending.Add(new(NewId(), t.Lat, t.Lon, (int)Math.Round(t.AltFt), (int)Math.Round(t.AglFt),
                (int)t.Hdg, (int)t.GsKt, (int)t.VsFpm, (int)t.FuelLb,
                now.ToString("yyyy-MM-ddTHH:mm:ssZ"), ++f.Seq, f.Status, (int)Math.Round(f.Distance),
                now.ToString("yyyy-MM-dd HH:mm:ss")));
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
            SetPill(SrvDot, SrvText, "Good", "Server online");
            Status.Text = "Tracking. Server up to date.";
        }
        catch (Exception ex) when (Api.Retryable(ex))
        {
            fails++;
            double wait = Math.Min(60, 5 * Math.Pow(2, fails - 1)) * (0.8 + Random.Shared.NextDouble() * 0.4);
            nextTry = DateTime.UtcNow.AddSeconds(wait);
            Log.Write($"Server unreachable ({ex.Message}). {f.Pending.Count} queued, retry in {wait:F0}s");
            SetPill(SrvDot, SrvText, "Warn", "Server unreachable");
            Status.Text = $"Server unreachable. {f.Pending.Count} reports queued, retrying.";
        }
        catch (HttpRequestException ex)
        {
            Log.Write("Server rejected an update, dropping it: " + ex.Message);
            f.Pending.Clear(); f.PendingStatus = null;
            Status.Text = "Server rejected an update: " + FriendlyError.Describe(ex);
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
        SubmitBtn.IsEnabled = CancelEnabled = false;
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
                notes = f.Notes.Count > 0 ? string.Join(" ", f.Notes) : null,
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
        CancelEnabled = SubmitBtn.IsEnabled = false;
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

    bool CancelEnabled { set { CancelBtn.IsEnabled = value; CancelBtn2.IsEnabled = value; CancelBtn3.IsEnabled = value; } }

    void SetPill(Ellipse dot, TextBlock text, string brushKey, string label)
    {
        string key = brushKey == "Muted" ? "Idle" : brushKey;   // neutral dot is dimmer than text
        dot.Tag = key;
        if (text.Text == label) return;
        dot.Fill = (Brush)FindResource(key);
        text.Text = label;
    }

    void Chk(TextBlock tb, bool? ok, string text)
    {
        string key = ok == true ? "Good" : ok == false ? "Warn" : "Muted";
        tb.Tag = key;
        tb.Text = text;
        tb.Foreground = (Brush)FindResource(key);
    }

    void ShowState(UiState st)
    {
        uiState = st;
        PanelSignIn.Visibility = st == UiState.SignIn ? Visibility.Visible : Visibility.Collapsed;
        PanelChoose.Visibility = st == UiState.Choose ? Visibility.Visible : Visibility.Collapsed;
        PanelTrack.Visibility = st == UiState.Tracking ? Visibility.Visible : Visibility.Collapsed;
        PanelArrived.Visibility = st == UiState.Arrived ? Visibility.Visible : Visibility.Collapsed;
        PanelHold.Visibility = st == UiState.Hold ? Visibility.Visible : Visibility.Collapsed;
        if (st == UiState.Choose && !demo) { readyTimer.Start(); ReadyTick(); } else readyTimer.Stop();
    }

    // The live numbers on the tracking screen, and the switch to the arrived screen
    void UpdateTiles(Flight f, Telemetry t)
    {
        Phase.Text = f.Phase.ToUpperInvariant();
        foreach (TextBlock tb in PhaseStrip.Children)
        {
            bool now = tb.Text == f.Phase;
            tb.FontWeight = now ? FontWeights.Bold : FontWeights.Normal;
            tb.Foreground = (Brush)FindResource(now ? "Text" : "Muted");
        }
        ValAlt.Text = $"{t.AltFt:N0} ft";
        ValGs.Text = $"{t.GsKt:N0} kt";
        ValVs.Text = $"{t.VsFpm:+#,0;-#,0;0} fpm";
        ValFuel.Text = $"{t.FuelLb:N0} lb";
        ValTime.Text = TimeSpan.FromSeconds(f.Seconds).ToString(@"hh\:mm\:ss");
        ValDist.Text = $"{f.Distance:N1} nm";
        if (f.Phase == "Arrived" && uiState != UiState.Arrived)
        {
            SumTime.Text = $"{Math.Round(f.Seconds / 60)} min";
            SumDist.Text = $"{f.Distance:N1} nm";
            SumFuel.Text = $"{f.FuelUsed:N0} lb";
            SumLanding.Text = f.LandingRate < 0 ? $"{f.LandingRate} fpm" : "-";
            SumOff.Text = f.BlockOff?.ToString("HH:mm") + " UTC";
            SumOn.Text = f.BlockOn?.ToString("HH:mm") + " UTC";
            ShowState(UiState.Arrived);
        }
    }

    // While choosing a flight: show whether the sim is ready, and only then allow Start
    void ReadyTick()
    {
        if (uiState != UiState.Choose || demo || sim == null) return;
        var t = sim.Read();
        bool up = t != null;
        bool loaded = t is { Ready: true };
        SetPill(SimDot, SimText, loaded ? "Good" : "Warn", !up ? "Sim not found" : loaded ? "Sim connected" : "No flight loaded");
        Chk(ChkSim, loaded, !up ? "Not found" : loaded ? "Ready" : "Load a flight");
        bool parked = loaded && t!.OnGround && t.GsKt <= 1;
        Chk(ChkPark, loaded ? parked : null, !loaded ? "-" : parked ? "Ready" : "Moving or airborne");
        Chk(ChkFuel, loaded ? t!.FuelLb > 0 : null, !loaded ? "-" : $"{t!.FuelLb:N0} lb");
        bool? near = null;
        string depText = "-";
        if (loaded && depLat is double la && depLon is double lo)
        {
            double nm = Math.Sqrt(Math.Pow((t!.Lon - lo) * Math.Cos(la * Math.PI / 180), 2) + Math.Pow(t.Lat - la, 2)) * 60;
            near = nm <= 5;
            depText = $"{depIcao}, {nm:F1} nm";
        }
        else if (loaded) depText = "Checking";
        Chk(ChkDep, near, depText);
        StartBtn.IsEnabled = loaded && parked && t!.FuelLb > 0 && near != false
                             && Bids.SelectedItem != null && Fleet.SelectedItem != null;
    }

    async Task LoadDeparture(Bid bid)
    {
        depLat = depLon = null; depIcao = null;
        if (demo || api == null || bid.Flight == null) return;
        string icao = bid.Flight["dpt_airport_id"]?.ToString() ?? "";
        try
        {
            var ap = await api.Send(HttpMethod.Get, $"airports/{icao}");
            depLat = Dbl(ap?["data"]?["lat"]); depLon = Dbl(ap?["data"]?["lon"]); depIcao = icao;
        }
        catch (Exception ex) { Log.Write("Departure lookup failed: " + ex.Message); }
    }

    async Task LoadArrival(Flight f, JsonNode b)
    {
        string icao = b["arr_airport_id"]?.ToString() ?? "";
        try
        {
            var ap = await api!.Send(HttpMethod.Get, $"airports/{icao}");
            f.ArrLat = Dbl(ap?["data"]?["lat"]); f.ArrLon = Dbl(ap?["data"]?["lon"]); f.ArrIcao = icao;
        }
        catch (Exception ex) { Log.Write("Arrival airport lookup failed: " + ex.Message); }
    }

    // The flight stopped somewhere that looks wrong: let the pilot say whether it is really over
    void Review(Flight f)
    {
        timer.Stop();
        Log.Write("Arrival needs a decision: " + f.ReviewReason);
        var answer = MessageBox.Show(this,
            f.ReviewReason + "\n\nYes: the flight is over, finish it.\nNo: the flight is not over. Put it on hold so I can load a saved flight.",
            "Is the flight over?", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes) f.ConfirmReview();
        else { f.StartHold(); lastBeat = DateTime.UtcNow; Status.Text = "Flight on hold. Load your saved flight, then press Resume."; ShowState(UiState.Hold); }
        if (!demo) f.Save();
        timer.Start();
    }

    void Hold_Click(object s, RoutedEventArgs e)
    {
        if (flight is not { } f) return;
        f.StartHold();
        if (!demo) f.Save();
        lastBeat = DateTime.UtcNow;
        Log.Write("Flight put on hold.");
        Status.Text = "Flight on hold. Load your saved flight, then press Resume.";
        ShowState(UiState.Hold);
    }

    void Resume_Click(object s, RoutedEventArgs e)
    {
        if (flight is not { } f || sim == null) return;
        var t = sim.Read();
        if (t == null || !t.Ready) { Status.Text = "Load your saved flight in the simulator first, then press Resume."; return; }
        timer.Stop();
        try
        {
            var (p, nm, fuelDiff) = f.FindMatch(t);
            if (p != null)
            {
                double mins = (f.Seconds - p.Seconds) / 60;
                var ask = MessageBox.Show(this,
                    $"Your flight matches a point {mins:N0} minutes earlier ({nm:F1} nm away).\n\nRoll the time, distance and fuel back to that point and continue?",
                    "Resume flight", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask != MessageBoxResult.Yes) return;
                f.RollBackTo(p, t);
                Log.Write($"Resumed from hold, rolled back {mins:F0} min (match {nm:F1} nm, fuel difference {fuelDiff:F0} lb).");
            }
            else
            {
                string where = f.Trail.Count == 0 ? "There is no saved position to match yet."
                    : $"This position doesn't match anywhere on your flight so far (the nearest saved point is {nm:N0} nm away).";
                var ask = MessageBox.Show(this, where + "\n\nContinue anyway? Time, distance and fuel keep counting from here.",
                    "Resume flight", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask != MessageBoxResult.Yes) return;
                f.ResumeHere(t);
                Log.Write("Resumed from hold at a new position, no rollback.");
            }
            f.PendingStatus = f.Status;
            if (!demo) f.Save();
            policy.Reset();
            last = DateTime.UtcNow;
            Status.Text = "Tracking resumed.";
            ShowState(UiState.Tracking);
        }
        finally { timer.Start(); }
    }

    void Settings_Click(object s, RoutedEventArgs e)
    {
        DemoMenu.IsEnabled = uiState == UiState.SignIn;   // changes the next time you press Connect
        SettingsMenu.PlacementTarget = SettingsBtn;
        SettingsMenu.IsOpen = true;
    }

    void Theme_Click(object s, RoutedEventArgs e)
    {
        bool light = ThemeMenu.IsChecked;
        Branding.Apply(Application.Current.Resources, light);
        Application.Current.ThemeMode = light ? ThemeMode.Light : ThemeMode.Dark;
        foreach (var dot in new[] { SimDot, SrvDot }) if (dot.Tag is string k) dot.Fill = (Brush)FindResource(k);
        foreach (var tb in new[] { ChkSim, ChkPark, ChkFuel, ChkDep }) if (tb.Tag is string k) tb.Foreground = (Brush)FindResource(k);
        Settings.SaveTheme(light);
    }

    // Packs the newest logs and basic details into a zip the pilot can send to airline staff
    void Report_Click(object s, RoutedEventArgs e)
    {
        string host = "(not signed in)";
        try { host = new Uri(Site.Text.Trim()).Host; } catch { }
        string info = string.Join("\r\n", new[]
        {
            $"{Branding.Current.Name} ACARS, WingACARS {AppInfo.Version}",
            $"Saved (UTC): {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}",
            $"Windows: {Environment.OSVersion}",
            $".NET: {Environment.Version}",
            $"Website: {host}",
            $"Screen: {uiState}, theme: {(Branding.IsLight ? "light" : "dark")}, demo: {demo}",
            $"Flight in progress: {(flight != null ? flight.Phase : "none")}",
            Branding.Error ?? "Branding: ok",
        });
        var dlg = new Microsoft.Win32.SaveFileDialog
        {
            FileName = $"{Branding.Current.Name}-problem-report-{DateTime.Now:yyyyMMdd-HHmmss}",
            DefaultExt = ".zip",
            Filter = "Zip file (*.zip)|*.zip",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            ProblemReport.Create(dlg.FileName, Log.Folder, flight != null ? Flight.JournalPath : null, info);
            Log.Write("Problem report saved: " + dlg.FileName);
            Status.Text = "Report saved. Send that file to your airline's staff.";
            System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{dlg.FileName}\"");
        }
        catch (Exception ex)
        {
            Log.Write("ERROR saving report: " + ex);
            Status.Text = "Could not save the report: " + ex.Message;
        }
    }

    void ForgetKey_Click(object s, RoutedEventArgs e)
    {
        Settings.Load().Save(Site.Text, null);
        Key.Password = "";
        Remember.IsChecked = false;
        Status.Text = "The saved API key was removed from this PC.";
    }

    void About_Click(object s, RoutedEventArgs e) =>
        MessageBox.Show($"{Branding.Current.Name} ACARS\nPowered by WingACARS {AppInfo.Version} (MIT licence)\n" +
                        $"Uses the FSUIPC Client DLL for .NET by Paul Henty.\n\nLogs: {Log.Folder}", "About");

    void OpenLogs_Click(object s, RoutedEventArgs e) =>
        System.Diagnostics.Process.Start("explorer.exe", Log.Folder);

    void End(string message)
    {
        Log.Write("END: " + message);
        timer.Stop();
        if (!demo) Flight.Delete();
        flight = null; sim = null;
        SubmitBtn.IsEnabled = CancelEnabled = StartBtn.IsEnabled = false;
        ConnectBtn.IsEnabled = true;
        Phase.Text = "";
        SetPill(SimDot, SimText, "Muted", "Sim idle");
        ShowState(UiState.SignIn);
        Status.Text = message;
    }
}
