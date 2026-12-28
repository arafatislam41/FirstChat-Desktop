using System.Windows.Media.Imaging;
namespace FirstChat;

public static class Acceptance
{
    public static async Task Run(string dir)
    {
        void Log(string msg) => File.AppendAllText(Path.Combine(dir, "acceptance.txt"), msg + Environment.NewLine);
        Shell? shell = null;
        try
        {
            if(ReleaseInfo.IsUpgrade("v1.0.0",false) || ReleaseInfo.IsUpgrade("v1.0.1-beta.1",true) ||
                ReleaseInfo.IsUpgrade("v1.0.1-beta.2",false) || !ReleaseInfo.IsUpgrade("v1.0.1",false) ||
                !ReleaseInfo.IsUpgrade("v1.0.1-beta.2",true) || !ReleaseInfo.IsUpgrade("v1.0.2",false)) throw new Exception("Update channel");
            Log("PASS stable version and optional beta update channel");
            string previous = Path.Combine(dir,"previous.fixture");
            if (File.Exists(previous))
            {
                string upgraded = Path.Combine(Paths.Root,"upgraded.db");
                File.Copy(previous, upgraded);
                using var old = new Store(upgraded);
                var saved = old.Recent().Single(s=>s.Thread=="synthetic" && s.Total==1248);
                if (saved.Protocol!=4 || saved.Mine!=416 || !old.MatchesTotals(saved)) throw new Exception("Beta 4 history");
                var backup = Path.Combine(Paths.Root,"history.fchistory");
                int entries = old.BackupHistory(backup);
                using var restored = new Store(Path.Combine(Paths.Root,"restored.db"));
                if (entries<1 || restored.RestoreHistory(backup)!=entries || restored.Read(saved.Id)?.Total!=1248 ||
                    restored.RestoreHistory(backup)!=0) throw new Exception("Restore mismatch");
                Log("PASS Beta 4 history, protected checkpoints and idempotent restore");
            }
            using (var store = new Store(Paths.Db))
            {
                var batch = Enumerable.Range(0, 1248).Select(i => new Item("s" + i, i % 3 == 0 ? "You" : "Sample", i % 3 == 0, 1735689600000 + (long)i * 7200000, i % 11 == 0 ? "photo" : i % 17 == 0 ? "link" : "text")).ToArray();
                store.Commit(Checkpoint.New("synthetic", "Import") with { State = "COMPLETED" }, batch, []);
            }
            var vm = new Coordinator(); shell = new Shell(vm) { ShowActivated = false, ShowInTaskbar = false, Width = 1160, Height = 740, Title = "FirstChat · synthetic verification" };
            shell.Show(); await Task.Delay(450);
            await shell.VerifyUI(dir);
            Log("PASS 12 views, light, dark, Bengali, tray hide/restore, queue");
            var a = await Task.Run(() => { using var s = vm.Open(); return Analytics.Compute(s, vm.History.First(), false); });
            foreach (var ext in new[] { "json", "csv", "xlsx", "html", "pdf" })
            {
                string path = Path.Combine(dir, "test." + ext); await ReportFile.Write(path, a);
                if (new FileInfo(path).Length < 150) throw new InvalidDataException(ext); Log("PASS " + ext);
            }
            using var host = new Browser(true);
            var window = new Window { Width = 880, Height = 720, ShowInTaskbar = false, ShowActivated = false, Content = host.View };
            window.Show(); await host.Init(Path.Combine(Paths.Root, "Synthetic")); await host.FixturePage(Diagnostics.Fixture(100)); window.Hide();
            var position = await host.ObserveAsync(Browser.Fixture, default);
            if (!await host.Restore(Browser.Fixture, 100, position.Height, default) ||
                await host.Restore(Browser.Fixture, 200, position.Height * 2, default))
                throw new Exception("position hint");
            await host.MoveAsync(Browser.Fixture, "latest", default);
            Log("PASS bounded scroll hint");
            vm.Selected = Browser.Fixture;
            vm.BrowserStatus = "Conversation";
            var counting = vm.Run(new(Browser.Fixture, "Count"), host, null, "");
            await shell.VerifyRunning(dir);
            var res = await counting;
            Log("PASS dashboard pause, acknowledgment, resume and narrow window");
            Log($"Browser {res?.Total} {res?.State} {res?.Mine}");
            if (res?.Total != 100 || res.Mine != 50 || res.State != "COMPLETED") throw new Exception("count");
            await host.View.ExecuteScriptAsync("""
                (() => {
                  const r = document.querySelectorAll('[data-message-id]');
                  r[0].innerHTML = '<audio></audio><button aria-label="Play voice message"></button>';
                  r[1].innerHTML = '<button aria-label="ভয়েস মেসেজ চালান"></button>';
                  r[2].dataset.messageType = "voice_note";
                  r[3].dataset.messageType = "missed_call";
                  r[4].innerHTML = '<div aria-label="Video call"></div>';
                  r[5].textContent = "Missed call";
                  r[6].innerHTML = '<blockquote><audio></audio></blockquote>Reply';
                  const popup = document.createElement("div");
                  popup.setAttribute("role","dialog");
                  popup.setAttribute("aria-label","Incoming call");
                  popup.innerText = "Incoming call";
                  document.body.append(popup);
                })()
                """);
            if (await host.ObserveAsync(Browser.Fixture, default) is not { Busy: true, CallActive: true }) throw new Exception("call overlay");
            await host.View.ExecuteScriptAsync("document.querySelector('[role=dialog]').remove()");
            var media = await host.ObserveAsync(Browser.Fixture, default);
            if (media.Busy || media.Rows.Count(x => x.Kind == "voice") != 3 ||
                media.Rows.Count(x => x.Event) != 2 || media.Rows[5].Kind != "text")
                throw new Exception("voice and call separation");
            Log("PASS voice players, call overlay, call cards, quoted audio and ordinary text");
            if (media.Rows.Any(x => x.Text != null)) throw new Exception("unexpected text");
            host.LogText = true;
            if ((await host.ObserveAsync(Browser.Fixture, default)).Rows[5].Text != "Missed call") throw new Exception("logging not enabled");
            host.LogText = false;
            await host.View.ExecuteScriptAsync("document.querySelector('[data-message-id]').setAttribute('data-message-id','changed')");
            await host.Settle(Browser.Fixture, 600, default);
            var changed = await host.ObserveAsync(Browser.Fixture, default);
            if (changed.Rows[0].Id != "changed" || changed.Rows.Any(x => x.Text != null)) throw new Exception("observer");
            Log("PASS dynamic ID, default privacy and opt-in text");
            using (var db = vm.Open())
            {
                var seedRows = Enumerable.Range(0, 6).Select(i => new Item("m" + i, i % 2 == 0 ? "You" : "Example", i % 2 == 0, 1700000000000L + i, "text", "example")).ToArray();
                var original = db.Commit(Checkpoint.New("export:example", "Import") with { State = "COMPLETED" }, seedRows, []);
                await host.FixturePage(Diagnostics.Fixture(10));
                var combo = await vm.Run(new(Browser.Fixture, "Hybrid", original.Id), host, null, "");
                if (combo?.Total != 10 || db.Read(original.Id)!.Total != 6) throw new Exception("hybrid");
                var logged = await vm.Run(new(Browser.Fixture, "Live", LogText: true), host, null, "");
                if (logged?.Total != 10 || db.Messages(logged.Id).Length != 10 || host.LogText) throw new Exception("journal");
                db.DeleteMessages(logged.Id);
                if (db.Messages(logged.Id).Length != 0) throw new Exception("clear text");
                Log("PASS hybrid overlap, immutable export and protected log lifecycle");
            }
            await host.FixturePage(Diagnostics.Fixture(8));
            await host.View.ExecuteScriptAsync("""
                (()=>{const r=document.querySelectorAll('[data-message-id]');
                r[0].innerHTML='<img alt="Photo"><img alt="Photo">caption';
                r[1].innerHTML='<a href="https://example.org/demo">story</a><a href="https://example.org/demo">preview</a>';
                r[2].innerHTML='<a href="/reel/123">reel</a><video></video>';
                r[3].innerHTML='<blockquote><a href="/reel/123">quoted reel</a></blockquote>my reply';
                r[4].innerHTML='<blockquote><img alt="Photo"></blockquote>another reply';
                r[5].innerHTML='<audio></audio>';
                r[6].innerHTML='<div aria-label="Missed audio call"></div>';
                r[7].innerHTML='<button aria-label="Play voice message"></button>';})()
                """);
            await host.ObserveAsync(Browser.Fixture,default);
            await host.View.ExecuteScriptAsync("""
                (()=>{const el=document.createElement('div');el.dataset.messageId="brief";
                log.insertBefore(el,log.querySelector('[data-message-id=m3]'));el.remove()})()
                """);
            await host.Settle(Browser.Fixture,330,default);
            var transient = await host.ObserveAsync(Browser.Fixture,default);
            if (transient.Transient?.Any(x=>x.SequenceEqual(new[]{"m2","brief","m3"}))!=true)
                throw new Exception("lost mutation");
            Log("PASS row inserted and removed between reads");
            await host.View.ExecuteScriptAsync("""
                (() => {
                    const copy = log.lastElementChild.cloneNode(true);
                    copy.style.display = 'none';
                    log.append(copy);
                    const quoted = log.querySelector('blockquote');
                    quoted.innerHTML += '<span data-message-id="quoted" hidden></span>';
                })()
                """);
            if ((await host.ObserveAsync(Browser.Fixture,default)).Busy) throw new Exception("Hidden clone or quote");
            await host.View.ExecuteScriptAsync("log.lastElementChild.dataset.messageId='pending'");
            var hidden = await host.ObserveAsync(Browser.Fixture,default);
            if (!hidden.Busy || hidden.Gaps is not [{Id:"pending",Left:"m7"}] || hidden.Rows.Length!=8)
                throw new Exception("Unrendered row");
            await host.View.ExecuteScriptAsync("log.lastElementChild.remove()");
            Log("PASS hidden clone, quoted ID and unresolved slot");
            await host.View.ExecuteScriptAsync("""
                (() => {
                    const placeholder=document.createElement('div');
                    placeholder.setAttribute('role','progressbar');
                    placeholder.style.height='20px';
                    log.insertBefore(placeholder,log.querySelector('[data-message-id=m4]'));
                })()
                """);
            var waiting=await host.ObserveAsync(Browser.Fixture,default);
            if(!waiting.Busy || waiting.Gaps is not [{Left:"m3",Id:null,Right:"m4"}])
                throw new Exception("Missing loading marker");
            await host.View.ExecuteScriptAsync("log.querySelector('[role=progressbar]').remove()");
            Log("PASS anonymous loading marker with both neighbours");
            var mixed = await vm.Run(new(Browser.Fixture,"Live"),host,null,"");
            if (mixed is not {Total:7, Calls:1, Shares:3, Photos:2, PhotoMessages:1, Links:1, Reels:1, Voices:2}) throw new Exception("mixed media");
            using (var db = vm.Open())
                if (Analytics.Compute(db,mixed,false).Types.GetValueOrDefault("reply")!=2) throw new Exception("quote attribution");
            Log("PASS two-photo album, reel, preview, quoted shares, call and players");
            await ReviewFixtures.Check(host,Log);
            vm.Last = mixed;
            await shell.CaptureProgress(dir);
            await host.FixturePage(Diagnostics.Fixture(8));
            var follow = vm.Run(new(Browser.Fixture, "Count", CatchUp: true), host, null, "");
            for (int i = 0; i < 60 && vm.Last?.Total != 8 && !follow.IsCompleted; i++) await Task.Delay(100);
            await host.View.ExecuteScriptAsync("""
                (()=>{const newRow=log.lastElementChild.cloneNode(true);newRow.dataset.messageId="later";log.appendChild(newRow);})()
                """);
            var updated = await follow;
            if (updated?.State != "COMPLETED" || updated.Total != 9) throw new Exception("new message reconciliation");
            Log("PASS post-scan catch-up");
            using var reader = new StreamReader(typeof(Shell).Assembly.GetManifestResourceStream("search-fixture.html")!);
            await host.FixturePage(await reader.ReadToEndAsync());
            var work = vm.Run(new(Browser.Fixture, "custom", Words: "Hello"), host, null, "");
            string state = "";
            for (int i = 0; i < 120 && !work.IsCompleted; i++)
            {
                await Task.Delay(500);
                if (vm.Last != null && state != vm.Last.State) { state = vm.Last.State; Log("Search " + state); }
                if (state == "STALLED") break;
            }
            if (!work.IsCompleted) vm.Cancel();
            var find = await work; Log("Finder " + find?.State);
            var marker = await host.View.ExecuteScriptAsync("document.querySelector('[role=log] [aria-label]')?.getAttribute('aria-label')?.includes('2021')===true");
            if (marker != "true" || find?.State is not ("EARLIEST_ACCESSIBLE_MESSAGE" or "BEGINNING_OF_AVAILABLE_HISTORY" or "FIRST_MESSAGE_VERIFIED")) throw new Exception("search");
            window.Close(); Log("PASS synthetic acceptance");
        }
        catch (Exception ex) { Log(ex.ToString()); Environment.ExitCode = 1; }
        finally { shell?.FinishTest(); }
    }
}
public sealed partial class Shell
{
    internal void FinishTest() { exiting = true; Close(); }
    internal async Task VerifyRunning(string dir)
    {
        Go(0);
        for(int i=0;i<80 && vm.Last?.Total!=100;i++) await Task.Delay(100);
        if (vm.Last?.Total!=100 || !vm.Running) throw new Exception("No running dashboard");
        Update();
        var button = (Button)LogicalTreeHelper.FindLogicalNode(layout,"DashboardAction");
        var peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(button);
        if (string.IsNullOrWhiteSpace(peer.GetName()) || !button.Focusable || !button.IsTabStop)
            throw new Exception("Inaccessible primary action");
        var clock = Stopwatch.StartNew();
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!vm.Paused || button.Content.ToString()!=L("Resume","চালান") || clock.ElapsedMilliseconds>250)
            throw new Exception("Pause control");
        for(int i=0;i<50 && !vm.PauseAcknowledged;i++) await Task.Delay(100);
        if (!vm.PauseAcknowledged || vm.Last?.Total!=100) throw new Exception("Pause not acknowledged");
        double priorWidth=Width;
        Width=800;Update();UpdateLayout();
        if (button.ActualWidth<50 || button.TranslatePoint(new Point(),layout).X+button.ActualWidth>layout.ActualWidth)
            throw new Exception("Clipped action");
        Width=priorWidth;
        button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(vm.Paused) throw new Exception("Failed to resume");
        UpdateLayout();
        var image = new RenderTargetBitmap((int)layout.ActualWidth,(int)layout.ActualHeight,96,96,PixelFormats.Pbgra32);
        image.Render(layout);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(Path.Combine(dir,"dashboard-running.png")); png.Save(file);
    }
    internal async Task CaptureProgress(string dir)
    {
        Go(7);
        await Task.Delay(150);
        UpdateLayout();
        var image=new RenderTargetBitmap((int)layout.ActualWidth,(int)layout.ActualHeight,96,96,PixelFormats.Pbgra32);
        image.Render(layout);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(Path.Combine(dir,"progress.png"));png.Save(file);
    }
    internal async Task VerifyUI(string dir)
    {
        void Capture(string name)
        {
            UpdateLayout();
            var bmp = new RenderTargetBitmap((int)layout.ActualWidth, (int)layout.ActualHeight, 96, 96, PixelFormats.Pbgra32); bmp.Render(layout);
            var png = new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(bmp)); using var file = File.Create(Path.Combine(dir, name + ".png")); png.Save(file);
        }
        for (int i = 0; i < 12; i++)
        {
            opt.Theme = i == 5 ? 2 : 1; Go(i); await Task.Delay(i == 5 ? 650 : 65);
            if (i == 0 || i == 5) Capture(i == 0 ? "dashboard" : "analytics");
        }
        if (vm.DashboardSession()!=null) throw new Exception("Unselected chat used previous totals");
        vm.Selected=Browser.Fixture;
        var synthetic=vm.History.First() with {Mode="Count",Thread=Browser.Fixture,Previous=["fixture"],
            Latest=["fixture"],Seconds=214,State="STALLED",Rendering=[new(null,"demo",null)]};
        vm.Last=synthetic;
        opt.Theme=1;
        Go(0); await Task.Delay(150); Capture("dashboard-review");
        if (vm.DashboardSession()?.Awaiting!=1) throw new Exception("Missing dashboard warning");
        vm.Last=synthetic with {Rendering=null,Review=["example"],LastReview=new(1246,1248,1,ReviewStop.Missing)};
        Go(7); await Task.Delay(80);
        if (LogicalTreeHelper.FindLogicalNode(layout,"ResumeSavedScan") is not Button { IsEnabled:true } ||
            TaskSession?.Id!=synthetic.Id || message?.Text!=StateLabel("STALLED") || quality==null || !quality.Text.Contains("Saved total held") ||
            !quality.Text.Contains("Not seen 2") || !quality.Text.Contains("Extra IDs on hold 1"))
            throw new Exception("Stopped scan lacks a working resume action");
        Capture("saved-review");
        opt.Bangla=true;
        Go(7); await Task.Delay(80);
        if(quality==null || !quality.Text.Contains("দেখা যায়নি 2") || !quality.Text.Contains("অতিরিক্ত আইডি যাচাই বাকি 1"))
            throw new Exception("Missing Bengali review summary");
        Capture("saved-review-bn");
        opt.Bangla=false;
        vm.Selected="https://fixture.invalid/t/other";
        if(vm.DashboardSession()!=null) throw new Exception("Wrong selected thread");
        vm.Selected=Browser.Fixture;
        vm.Last=synthetic with {State="COMPLETED",Rendering=null};
        opt.Bangla=true;opt.Theme=2;
        Go(0);await Task.Delay(150); Capture("dashboard-bn");
        vm.Last=null; vm.Selected=null;
        opt.Bangla = true; Go(2); await Task.Delay(120); Capture("bengali");
        var job = new Job(Browser.Fixture, "Count");
        if (!vm.Enqueue(job) || vm.Enqueue(job) || !tray.Visible) throw new Exception("queue");
        HideAll(); if (IsVisible) throw new Exception("tray"); Show(); HideAll();
    }
}
