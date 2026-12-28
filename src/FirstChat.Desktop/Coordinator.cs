using CommunityToolkit.Mvvm.ComponentModel;
using System.Net.NetworkInformation;
namespace FirstChat;

public record Options
{
    public bool Bangla { get; set; }
    public int Theme { get; set; }
    public int Speed { get; set; } = 1;
    public bool EarlyPoll { get; set; }
    public bool Tray { get; set; } = true;
    public bool Notify { get; set; } = true;
    public bool Names { get; set; }
    public bool Battery { get; set; }
    public bool Awake { get; set; }
    public bool Startup { get; set; }
    public bool Beta { get; set; }
    public int Days { get; set; } = 30;
    public string Words { get; set; } = "";
    public int Search { get; set; } = 0;
}
public record Job(string Route, string Mode, string? Id = null, string? Date = null, string? Words = null, bool LogText = false, bool CatchUp = false)
{
    public string Label => Token.Hash(Route)[..8] + "   /   " + Mode;
}
public sealed partial class Coordinator : ObservableObject
{
    public readonly Options Settings;
    public readonly List<Job> Queue = [];
    public Store Open() => new(Paths.Db);
    public Coordinator()
    {
        using var store = Open();
        Settings = JsonSerializer.Deserialize<Options>(store.Setting("options") ?? "{}") ?? new();
        store.Prune(Settings.Days);
        Queue.AddRange(JsonSerializer.Deserialize<List<Job>>(store.Setting("queue") ?? "[]") ?? []);
        Selected = store.Setting("selected");
        Refresh();
    }
    public void Persist() { using var s = Open(); s.Setting("options", JsonSerializer.Serialize(Settings)); s.Setting("selected", Selected ?? ""); s.Setting("queue", JsonSerializer.Serialize(Queue)); }
    public List<Checkpoint> History = [];
    public void Refresh() { using var s = Open(); History = s.Recent(); }
    public bool Enqueue(Job task)
    {
        if (Queue.Any(j => j.Route == task.Route && j.Mode == task.Mode && j.Date == task.Date) || Active == task || Queue.Count >= 100) return false;
        Queue.Add(task); Persist(); return true;
    }
    public string? Selected;
    public Job? Active;
    public Checkpoint? Last;
    public string? Viewing;
    public bool QueuePaused = true;
    public bool Running => cancel != null;
    public bool Paused => control.Paused;
    public bool PauseAcknowledged => control.PauseAcknowledged;
    CancellationTokenSource? cancel;
    ScanControl control = new();
    public volatile bool RetryRequested;
    public bool UserPaused { get; private set; }
    readonly Queue<(long Time, long Added)> rates = new();
    long? reportedTotal;
    long started;
    public long LastMinute => Activity()[^1];
    public long[] Activity()
    {
        long now = Environment.TickCount64;
        while (rates.Count > 0 && now - rates.Peek().Time >= 600_000) rates.Dequeue();
        long[] series = new long[Math.Clamp((int)((now - started) / 60_000) + 1, 1, 10)];
        foreach (var item in rates)
        {
            int bucket = series.Length - 1 - (int)((now - item.Time) / 60_000);
            if (bucket >= 0) series[bucket] += item.Added;
        }
        return series;
    }

    public bool UpdateStopped { get; private set; }
    public Checkpoint? DashboardSession()
    {
        if (Active != null) return Last?.Thread == Active.Route || Active.Mode == "Import" ? Last : null;
        if (string.IsNullOrWhiteSpace(Selected)) return null;
        if (UpdateStopped && Last?.Thread == Selected) return History.FirstOrDefault(s=>s.Id==Last.Id);
        if (Last?.Thread == Selected && Last.Mode is "Count" or "Scroll" or "Hybrid" or "Live")
            return Last;
        return History.FirstOrDefault(s => s.Thread == Selected && s.Mode is "Count" or "Scroll" or "Hybrid" or "Live");
    }
    public bool Suspended;
    public bool Offline;
    [ObservableProperty] string message = "Ready";
    [ObservableProperty] string browserStatus = "Not opened";
    public void Pause(bool flag, bool automatic = false) { if (!Running) return;
        if (!automatic) UserPaused = flag;
        control.Paused = flag || UserPaused; Message = control.Paused ? "PAUSED" : "RUNNING"; }
    public void Cancel() { QueuePaused = true; cancel?.Cancel(); }
    public int Delay => Settings.Speed switch { 0 => 1100, 2 => 330, _ => 600 };
    public async Task<Checkpoint?> Run(Job job, Browser? browser, string[]? files, string self)
    {
        if (Running) return null;
        bool logging = job.LogText && job.Mode is "Count" or "Import" or "Live";
        if (browser != null) browser.LogText = logging;
        UpdateStopped = false;
        rates.Clear(); started = Environment.TickCount64; reportedTotal = job.Id == null ? 0 : null; UserPaused = false;
        Active = job; cancel = new(); var ct = cancel.Token;
        control = new() { Interval = Delay }; Message = "INITIALIZING"; Last = null;
        var progress = new Progress<ProgressInfo>(p => { if (!ReferenceEquals(Active,job)) return;
            long now = Environment.TickCount64;
            if (reportedTotal is long previous && p.Session.Total > previous)
                rates.Enqueue((now,p.Session.Total-previous));
            reportedTotal = p.Session.Total;
            while (rates.Count > 0 && rates.Peek().Time <= now - 600_000) rates.Dequeue();
            Last = p.Session; if (!Paused) Message = p.Session.State + "  ·  " + p.Detail; });
        Action<ProgressInfo> emit = ((IProgress<ProgressInfo>)progress).Report;
        try
        {
            var result = await Task.Run(async () =>
            {
                using var store = Open();
                store.LogText = logging;
                if (files != null) return Importer.Analyze(files, store, self, Settings.Names, emit, ct);
                if (browser == null) throw new CoverageException("Not connected");
                if (job.Mode == "Hybrid" && job.Id != null)
                {
                    var seed = store.SeedHybrid(job.Id, job.Route);
                    bool done = false;
                    try
                    {
                        var merged = await new Counter(browser, store, control, emit).Run(seed with { State = "COMPLETED" }, Settings.Names, ct, true);
                        done = merged.State == "COMPLETED";
                        if (!done) { ct.ThrowIfCancellationRequested(); throw new CoverageException("Export edge unavailable"); }
                        return merged;
                    }
                    finally { if (!done) { store.Forget(seed.Id); Last = null; } }
                }
                var s = job.Id == null ? Checkpoint.New(job.Route, job.Mode) : store.Read(job.Id) ?? throw new InvalidDataException();
                if (s.Thread != job.Route) throw new InvalidDataException();
                if (job.Mode == "Live")
                {
                    // This mode only counts the mounted window. A visual
                    // refresh can be retried in place without scrolling.
                    for(int retry=0;;retry++)
                    {
                        var batch = await browser.ObserveAsync(job.Route, ct);
                        if (batch.Busy || batch.Lost || batch.Block!=HistoryBlock.None || batch.Rows.Length == 0)
                            throw new CoverageException("No records");
                        var rows = MessageIdentityEngine.MergeWindow(batch.Rows.Where(x => x.Stable).ToArray());
                        if (rows.Length == 0) throw new CoverageException("No verified IDs");
                        var reason=await browser.CheckHistoryAsync(job.Route,ct);
                        if(reason==HistoryBlock.Recheck && retry<3)
                        {
                            await control.Wait(150*(retry+1),ct);
                            continue;
                        }
                        if(reason!=HistoryBlock.None) throw new CoverageException("Conversation changed");
                        return store.Commit(s with { State = "PARTIALLY_COMPLETED", Ambiguous = batch.Rows.Any(x => !x.Stable) }, rows, [], Settings.Names, ct);
                    }
                }
                if (job.Mode is "Count" or "Update" or "Scroll")
                {
                    bool accelerated = Settings.EarlyPoll;
                    if (Settings.Speed != 0) control.Settle = (ms, token) =>
                        browser.Settle(job.Route, ms, token, accelerated && control.CanPollEarly);
                    var engine = new Counter(browser, store, control, emit);
                    var counted = await engine.Run(s, Settings.Names, ct, job.Mode == "Update");
                    if (job.Mode != "Count" || !job.CatchUp || counted.State != "COMPLETED" || ct.IsCancellationRequested)
                        return counted;
                    emit(new(counted, "Checking messages received during this scan"));
                    return await engine.Run(counted, Settings.Names, ct, true);
                }
                return await Search(browser, store, s, job, emit, ct);
            }, ct);
            bool StoredComplete(string id) { using var saved = Open(); return saved.Read(id)?.State=="COMPLETED"; }
            UpdateStopped = result.State != "COMPLETED" && (job.Mode == "Update" ||
                job.CatchUp && StoredComplete(result.Id));
            Last = result; Viewing = result.Id; if (!Message.StartsWith(result.State + "  ·")) Message = result.State;
            return result;
        }
        catch (OperationCanceledException) { Message = "CANCELLED"; return null; }
        catch (Exception ex)
        {
            Paths.Log("task_" + ex.GetType().Name);
            Message = job.Mode == "Hybrid" ? "No merge. Check stable IDs, sender names and timestamps. Original export preserved." : ex switch { CoverageException => "STALLED · Open the original conversation", InvalidDataException => "Invalid or mixed inputs. Use one readable conversation.", _ => "FAILED · Check the browser, local data or free space." };
            return null;
        }
        finally { if (browser != null) browser.LogText = false; Active = null; cancel.Dispose(); cancel = null; Refresh(); }
    }
    sealed record Info(string Phase, bool Done, int Completed, int Total, JsonElement Cursor);
    async Task<Checkpoint> Search(Browser browser, Store store, Checkpoint s, Job job, Action<ProgressInfo> emit, CancellationToken ct)
    {
        string handle = Guid.NewGuid().ToString("N"); var started = Stopwatch.StartNew(); long seconds = s.Seconds;
        string[] words = (job.Words ?? Settings.Words).Split(['\n', ',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (job.Mode == "custom" && !words.Any(x => x.Length >= 2)) throw new InvalidDataException();
        if (s.Cursor != null && job.Date == null && job.Mode == "target-date") { using var data = JsonDocument.Parse(s.Cursor); if (data.RootElement.TryGetProperty("date", out var saved)) job = job with { Date = saved.GetString() }; }
        var plan = Token.Hash(JsonSerializer.Serialize(new { job.Mode, job.Date, words }));
        JsonElement? cursor = null;
        if (s.Cursor != null)
        {
            using var doc = JsonDocument.Parse(s.Cursor);
            if (doc.RootElement.GetProperty("plan").GetString() != plan) throw new InvalidDataException();
            cursor = doc.RootElement.GetProperty("data").Clone();
        }
        var options = new { searchMode = job.Mode == "custom" ? "exhaustive" : job.Mode, enabledCategories = job.Mode == "custom" ? new[] { "_custom_only" } : Array.Empty<string>(), targetDate = job.Date, customKeywords = words, autoResume = cursor != null };
        string? prior = null; int stalled = 0; bool paused = false;
        s = store.Save(s);
        try
        {
            await browser.Eval<bool>(job.Route, new { thread = job.Route, action = "search", handle, cursor, options }, ct);
            while (true)
            {
                await Task.Delay(650, ct);
                string cmd = control.Paused != paused ? control.Paused ? "pause" : "resume" : RetryRequested ? "retry" : "state";
                paused = control.Paused; RetryRequested = false;
                var info = await browser.Poll<Info>(job.Route, handle, cmd, ct);
                if (info.Phase.Length > 80 || !System.Text.RegularExpressions.Regex.IsMatch(info.Phase, "^[A-Z_]+$") || info.Completed < 0 || info.Total < 0) throw new InvalidDataException();
                var next = info.Cursor.ValueKind == JsonValueKind.Object ? JsonSerializer.Serialize(new { plan, date = job.Date, data = info.Cursor }) : null;
                if (next?.Length > 200000) throw new InvalidDataException();
                s = s with { Seconds = seconds + (long)started.Elapsed.TotalSeconds, Cursor = next, State = info.Phase };
                if (next != prior || info.Done) { prior = next; s = store.Save(s); }
                emit(new(s, $"{info.Completed} / {info.Total} keywords"));
                if (info.Done) return s;
                if (!paused && info.Phase == "STALLED") { if (++stalled > 900) return store.Save(s); } else stalled = 0;
            }
        }
        catch (OperationCanceledException) { return store.Save(s with { State = "CANCELLED" }); }
        catch { return store.Save(s with { State = "STALLED" }); }
        finally { try { await browser.Poll<Info>(job.Route, handle, "stop", default); } catch { } }
    }
}
