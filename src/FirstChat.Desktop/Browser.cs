using System.Reflection;
namespace FirstChat;

public sealed class Browser : IConversationAdapter, IPositionHint, IHistoryGuard, IDisposable
{
    public readonly BrowserSurface View = new();
    readonly bool test;
    public const string Fixture = "https://fixture.invalid/t/test";
    public Browser(bool synthetic = false) { test = synthetic; View.Active = test; }
    public string? Current => test ? Fixture : Ready ? Token.Thread(View.Source?.AbsoluteUri) : null;
    bool failed;
    int unresponsive, reloads;
    long navigation;
    long observedNavigation=-1;
    public bool NeedsRestart => failed;
    public bool LogText;
    readonly string reader = "__fcRead" + Guid.NewGuid().ToString("N");
    string? installed;
    public async Task Settle(string thread, int budget, CancellationToken ct, bool early = false)
    {
        // Checking sooner never changes the DOM quiet period or the number of
        // independent reads. Counters revert to normal timing after uncertainty.
        var elapsed = Stopwatch.StartNew();
        int pause = early ? 140 : 200;
        while (elapsed.ElapsedMilliseconds < budget)
        {
            int left = budget - (int)elapsed.ElapsedMilliseconds;
            await Task.Delay(Math.Clamp(left, 0, pause), ct);
            if (await Eval<bool>(thread, new { thread, action = "settled" }, ct)) return;
            pause = early ? 60 : 100;
        }
    }
    public bool Ready => !failed && View.CoreWebView2 != null;
    public event Action<string>? Status;
    static readonly JsonSerializerOptions json = new(JsonSerializerDefaults.Web);
    static string Resource(string suffix)
    {
        var asm = typeof(Browser).Assembly;
        using var stream = asm.GetManifestResourceStream(asm.GetManifestResourceNames().Single(x => x.EndsWith(suffix)))!;
        return new StreamReader(stream).ReadToEnd();
    }
    static readonly string script = Resource("dom.js");
    public async Task Init(string profile)
    {
        var env = await CoreWebView2Environment.CreateAsync(null, profile);
        await View.EnsureCoreWebView2Async(env);
        var core = View.CoreWebView2;
        core.Settings.IsPasswordAutosaveEnabled = false;
        core.Settings.IsGeneralAutofillEnabled = false;
        core.Settings.IsWebMessageEnabled = false;
        core.Settings.AreHostObjectsAllowed = false;
        core.Settings.AreDevToolsEnabled = false;
        core.Settings.AreDefaultContextMenusEnabled = false;
        core.Settings.IsStatusBarEnabled = false;
        core.NavigationStarting += (_, e) =>
        {
            if (!Token.Allowed(e.Uri) && !(test && e.Uri.StartsWith("data:text/html")) && e.Uri != "about:blank") { e.Cancel = true; Status?.Invoke("Navigation blocked"); return; }
            navigation++;
            installed = null;
            Status?.Invoke("Loading");
        };
        core.NavigationCompleted += (_, e) => Status?.Invoke(e.IsSuccess ? Current != null ? "Conversation" : "Browser ready" : "Load failed");
        core.NewWindowRequested += (_, e) => { e.Handled = true; if (Token.Allowed(e.Uri)) core.Navigate(e.Uri); };
        core.DownloadStarting += (_, e) => e.Cancel = true;
        core.PermissionRequested += (_, e) => e.State = CoreWebView2PermissionState.Deny;
        core.ProcessFailed += (_, e) =>
        {
            Status?.Invoke("Browser interrupted");
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
            {
                failed = true;
                return;
            }
            if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive && ++unresponsive < 2)
                return;
            if (e.ProcessFailedKind is CoreWebView2ProcessFailedKind.RenderProcessExited or CoreWebView2ProcessFailedKind.RenderProcessUnresponsive)
            {
                if (++reloads > 2) { failed = true; return; }
                try { core.Reload(); } catch { failed = true; }
            }
        };
    }
    public Task<T?> Eval<T>(string thread, object command, CancellationToken ct) => View.Dispatcher.InvokeAsync(async () =>
    {
        if (Current != thread || !Ready) throw new CoverageException("Select the original thread");
        long generation = navigation;
        string args = JsonSerializer.Serialize(command, json);
        string raw = "null";
        if (installed == thread)
            raw = await View.ExecuteScriptAsync($"globalThis.{reader} ? globalThis.{reader}.run({args}) : 'missing'").WaitAsync(TimeSpan.FromSeconds(20), ct);
        if ((installed != thread || raw == "\"missing\"") && generation == navigation && Current == thread)
        {
            var expression = "(()=>{globalThis."+reader+"?.dispose?.();"+ script + "\n globalThis." + reader + "=FC; return FC.run(" + args + ")})()";
            raw = await View.ExecuteScriptAsync(expression).WaitAsync(TimeSpan.FromSeconds(20), ct);
            installed = generation != navigation ? null : thread;
        }
        if (generation != navigation || Current != thread || raw.Length > 8000000 || raw == "null") throw new CoverageException("Conversation unavailable");
        unresponsive = 0;
        return JsonSerializer.Deserialize<T>(raw, json);
    }).Task.Unwrap();
    public async Task<Frame> ObserveAsync(string thread, CancellationToken ct)
    {
        long generation=Interlocked.Read(ref navigation);
        var f = await Eval<Frame>(thread, new { thread, action = "observe", logText = LogText }, ct) ?? throw new CoverageException("Missing frame");
        if (f.Route != thread || f.Rows == null || f.Rows.Length > 25000) throw new CoverageException("Invalid batch");
        foreach (var item in f.Rows) item.Validate();
        observedNavigation=generation;
        return f;
    }
    public async Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)
    {
        if(observedNavigation!=Interlocked.Read(ref navigation)) return HistoryBlock.Changed;
        var state=await Eval<HistoryBlock>(thread,new { thread,action="guard" },ct);
        return observedNavigation==Interlocked.Read(ref navigation) ? state : HistoryBlock.Changed;
    }
    public Task<bool> Restore(string route, double position, double height, CancellationToken ct) =>
        Eval<bool>(route, new { thread = route, action = "restore", position, height }, ct);
    public async Task MoveAsync(string thread, string action, CancellationToken ct)
    {
        if (await Eval<bool>(thread, new { thread, action }, ct) != true) throw new CoverageException("Action not available");
    }
    public async Task FixturePage(string html)
    {
        if (!test) throw new InvalidOperationException();
        var done = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnLoad(object? o, CoreWebView2NavigationCompletedEventArgs e) => done.TrySetResult(e.IsSuccess);
        View.NavigationCompleted += OnLoad; View.NavigateToString(html);
        try { if (!await done.Task.WaitAsync(TimeSpan.FromSeconds(15))) throw new Exception("fixture"); } finally { View.NavigationCompleted -= OnLoad; }
    }
    public Task<T> Poll<T>(string thread, string handle, string cmd, CancellationToken ct) => View.Dispatcher.InvokeAsync(async () =>
    {
        if (Current != thread || !Guid.TryParseExact(handle, "N", out _)) throw new CoverageException("Thread changed");
        var response = await View.ExecuteScriptAsync("globalThis.__fc" + handle + "?.(" + JsonSerializer.Serialize(cmd) + ")").WaitAsync(TimeSpan.FromSeconds(12), ct);
        if (response.Length > 300000 || Current != thread) throw new CoverageException("Search stopped");
        return JsonSerializer.Deserialize<T>(response, json) ?? throw new CoverageException("Search unavailable");
    }).Task.Unwrap();
    public void Dispose() => View.Dispose();
}
