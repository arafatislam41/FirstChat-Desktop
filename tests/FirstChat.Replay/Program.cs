using FirstChat;
using System.IO;
using System.Diagnostics;
using System.Windows;
using Frame = FirstChat.Frame;

partial class Probe
{
    static readonly string Route = Browser.Fixture;
    static readonly string Folder = Path.GetFullPath("artifacts/replay-" + Guid.NewGuid().ToString("N"));
    static void Log(string msg) { File.AppendAllText(Path.Combine(Folder, "results.txt"), msg + "\n"); }
    [STAThread]
    static int Main()
    {
        Directory.CreateDirectory(Folder);
        Console.WriteLine(Folder);
        var app = new Application();
        app.Startup += async (_, _) =>
        {
            try { await Run(); Log("PASS harness"); app.Shutdown(0); }
            catch (Exception ex) { Log(ex.GetType().Name + " " + ex.Message); app.Shutdown(1); }
        };
        return app.Run();
    }
    class Fake(Func<int, int, Frame> observe) : IConversationAdapter
    {
        public int reads, moves;
        public Task<Frame> ObserveAsync(string route, CancellationToken token)
        {
            if (++reads > 3000) throw new InvalidDataException();
            return Task.FromResult(observe(reads, moves));
        }
        public Task MoveAsync(string route, string action, CancellationToken token)
        {
            if (action == "older") moves++;
            return Task.CompletedTask;
        }
    }
    static Frame WindowOf(int from, int n, int total, int missing = -1)
    {
        var rows = Enumerable.Range(from, n).Where(i => i != missing).Select(i => new Item("m" + i, i % 2 == 0 ? "You" : "Other", i % 2 == 0, 1700000000000 + i * 1000, i % 7 == 0 ? "voice" : "text")).ToArray();
        return new(Route, rows, from + n == total, from == 0, from == 0, false, false, from * 48, total * 48);
    }
    class Replay(Browser host) : IConversationAdapter
    {
        int end = 1000;
        public async Task<Frame> ObserveAsync(string route, CancellationToken token)
        {
            var f = await host.ObserveAsync(route, token);
            return f with { Bottom = end == 1000, Top = end == 40, Evidence = end == 40, Position = end - 40 };
        }
        public async Task MoveAsync(string route, string action, CancellationToken token)
        {
            if (action != "older") throw new InvalidDataException("unexpected direction");
            end = Math.Max(40, end - 10);
            await host.View.Dispatcher.InvokeAsync(() => host.View.ExecuteScriptAsync("Array.from(log.querySelectorAll('div')).forEach((n,j)=>n.dataset.messageId='m'+(" + (end - 40) + "+j))")).Task.Unwrap();
        }
    }
    // Same jump in both feeds. Only the second supports small local movements.
    class JumpFeed(int threshold) : IConversationAdapter
    {
        int offset=960;
        public bool Jumped;
        public Task<Frame> ObserveAsync(string route,CancellationToken ct) => Task.FromResult(WindowOf(offset,40,1000));
        public Task MoveAsync(string route,string action,CancellationToken ct)
        {
            if (action=="latest") offset=960;
            else if (action=="backtrack") offset=Math.Min(960,offset+10);
            else if (action=="older" && offset<=threshold && !Jumped) { offset-=50;Jumped=true; }
            else offset=Math.Max(0,offset-10);
            return Task.CompletedTask;
        }
    }
    class LocalFeed(int threshold): JumpFeed(threshold), IPositionHint
    {
        public Task<bool> Restore(string route,double position,double height,CancellationToken ct)=>Task.FromResult(false);
    }
    static async Task Recovery(Store store)
    {
        foreach (int threshold in new[]{710,610,510,410,310})
        foreach (bool local in new[]{false,true})
        {
            JumpFeed feed=local?new LocalFeed(threshold):new JumpFeed(threshold);
            long delay=0;
            bool back=false;
            var control=new ScanControl { Interval=600,Delay=(ms,_)=>{ if(feed.Jumped && !back)delay+=ms; return Task.CompletedTask; } };
            var cp=await new Counter(feed,store,control,p=>{if(feed.Jumped && p.Session.Total>1000-threshold) back=true;})
                .Run(Checkpoint.New(Route),false,default);
            Log($"jump at={threshold} nearby={local} simulatedRecoveryMs={delay} count={cp.Total} state={cp.State}");
            if(!back || cp.Total!=1000 || cp.Mine!=500 || cp.State!="COMPLETED")throw new InvalidDataException("jump");
        }
    }
    static async Task Run()
    {
        using var store = new Store(Path.Combine(Folder, "synthetic.db"));
        await Recovery(store);
        foreach (int interval in new[] { 1100, 600, 330 })
        {
            var fake = new Fake((r, m) => WindowOf(Math.Max(0, 960 - 10 * m), 40, 1000));
            long waits = 0;
            var ctrl = new ScanControl { Interval = interval, Delay = (ms, ct) => { waits += ms; return Task.CompletedTask; } };
            var cp = await new Counter(fake, store, ctrl, _ => { }).Run(Checkpoint.New(Route), false, default);
            Log($"1000 step10 interval={interval}ms reads={fake.reads} moves={fake.moves} requestedWaitMs={waits} actual={cp.Total} {cp.State}");
        }
        foreach (int omit in new[] { -1, 0, 1, 2, 3, 4, 5, 6, 7, 8 })
        {
            var fake = new Fake((r, m) => WindowOf(0, 10, 10, r <= 3 ? omit : -1));
            var ctrl = new ScanControl { Delay = (_, _) => Task.CompletedTask };
            var cp = await new Counter(fake, store, ctrl, _ => { }).Run(Checkpoint.New(Route), false, default);
            if (cp.Total != 10 || cp.State != "COMPLETED") throw new InvalidDataException("lost row"); Log($"late index={omit} expected=10 actual={cp.Total} state={cp.State} reads={fake.reads} recordedVoice={store.Records(cp.Id).Count(x => x.Kind == "voice")}");
        }
        using var host = new Browser(true);
        var w = new Window { ShowInTaskbar = false, ShowActivated = false, WindowState = WindowState.Minimized, Content = host.View };
        w.Show(); await host.Init(Path.Combine(Folder, "fixture")); await host.FixturePage(Diagnostics.Fixture(40)); w.Hide();
        var args = Environment.GetCommandLineArgs();
        if (args.Contains("--regression") || args.Contains("--pairs") || args.Contains("--slow-history"))
        {
            await GuardedReplay(host, store, args.Contains("--pairs"), args.Contains("--slow-history"));
            return;
        }
        foreach (bool adaptive in new[] { true, false })
        {
            await host.FixturePage(Diagnostics.Fixture(40, 960));
            var timer = Stopwatch.StartNew();
            var control = new ScanControl { Interval = 600 };
            if (adaptive) control.Settle = (ms, ct) => host.Settle(Route, ms, ct);
            var replay = new Replay(host);
            var cp = await Task.Run(() => new Counter(replay, store, control, _ => { }).Run(Checkpoint.New(Route), false, default));
            Log($"Replay adaptive={adaptive} total={cp.Total} self={cp.Mine} status={cp.State} wallMs={timer.ElapsedMilliseconds}");
            if (cp.Total != 1000 || cp.Mine != 500 || cp.State != "COMPLETED") throw new InvalidDataException("replay");
        }
        var script = File.ReadAllText("src/FirstChat.Desktop/Browser/dom.js");
        var call = "FC.run({thread:'https://fixture.invalid/t/test',action:'observe'})";
        var full = "(()=>{" + script + "\nreturn " + call + "})()";
        await host.View.ExecuteScriptAsync("(()=>{" + script + "\nglobalThis.__fixtureRead=()=>" + call + "})()");
        var cached = "globalThis.__fixtureRead()";
        string sample = await host.View.ExecuteScriptAsync(full);
        if (sample == "null" || sample != await host.View.ExecuteScriptAsync(cached) || (await host.ObserveAsync(Route, default)).Rows.Length != 40) throw new Exception("sample mismatch");
        var list = new Dictionary<string, List<double>> { { "bundle", [] }, { "cached", [] } };
        for (int i = 0; i < 110; i++)
        {
            foreach (var key in i % 2 == 0 ? new[] { "bundle", "cached" } : new[] { "cached", "bundle" })
            {
                var sw = Stopwatch.StartNew();
                string raw = await host.View.ExecuteScriptAsync(key == "bundle" ? full : cached);
                var ms = sw.Elapsed.TotalMilliseconds;
                if (raw != sample) throw new Exception("different output");
                if (i >= 10) list[key].Add(ms);
            }
        }
        foreach (var pair in list)
        {
            pair.Value.Sort();
            Log($"{pair.Key} 40 rows x100 medianMs={pair.Value[50]:F3} p95Ms={pair.Value[94]:F3}");
        }
    }
}
