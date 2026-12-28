using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace FirstChat;

public sealed partial class Shell
{
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
    bool launching, autoPaused, awake;
    void InitTray()
    {
        tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application;
        tray.Text = "FirstChat Desktop"; tray.Visible = true; tray.DoubleClick += (_, _) => Restore();
        var menu = new Forms.ContextMenuStrip();
        void ActionItem(string text, Action call) => menu.Items.Add(text, null, (_, _) => Dispatcher.InvokeAsync(call));
        ActionItem(L("Open FirstChat", "ফার্স্টচ্যাট খুলুন"), Restore);
        ActionItem(L("View progress", "অগ্রগতি"), () => { Restore(); Go(7); });
        ActionItem(L("Pause", "বিরতি"), () => vm.Pause(true));
        ActionItem(L("Resume", "চালু"), () => vm.Pause(false));
        ActionItem(L("Stop and save", "থামান ও সংরক্ষণ"), vm.Cancel);
        menu.Items.Add(new Forms.ToolStripSeparator());
        ActionItem(L("Exit", "প্রস্থান"), Exit); tray.ContextMenuStrip = menu;
        tray.BalloonTipClicked += (_, _) => { Restore(); Go(5); };
    }
    void Restore() { Show(); WindowState = WindowState.Normal; Activate(); }
    void HideAll() { browser.Hide(); Hide(); }
    void Exit()
    {
        if (vm.Running || launching) { waitingExit = true; vm.Cancel(); return; }
        exiting = true; Dispatcher.InvokeAsync(Close);
    }
    void Power(object sender, PowerModeChangedEventArgs e) => Dispatcher.InvokeAsync(() => { vm.Suspended = e.Mode == PowerModes.Suspend; Tick(); });
    void Tick()
    {
        me.Refresh(); var now = DateTime.UtcNow.Ticks; var cpu = me.TotalProcessorTime.Ticks;
        double percent = ticks == 0 ? 0 : 100.0 * (cpu - cpuTicks) / Math.Max(1, now - ticks) / Environment.ProcessorCount;
        cpuTicks = cpu; ticks = now;
        string edge = "";
        try
        {
            if (browser.Host?.Ready == true)
            {
                using var child = Process.GetProcessById((int)browser.Host.View.CoreWebView2.BrowserProcessId);
                edge = $"    ·    WebView2 parent {child.WorkingSet64 / 1048576:N0} MB";
                var uri = browser.Host.View.Source;
                if (uri != null && uri.AbsolutePath.Contains("login")) vm.BrowserStatus = "WAITING_FOR_LOGIN";
                else if (browser.Host.Current != null) vm.BrowserStatus = L("Conversation available", "চ্যাট পাওয়া গেছে");
            }
        }
        catch { vm.BrowserStatus = "Browser interrupted"; }
        metrics = $"CPU {percent:F1}%    ·    App {me.WorkingSet64 / 1048576:N0} MB" + edge;
        if (vm.Running && vm.Active?.Mode != "Import")
        {
            vm.Offline = !NetworkInterface.GetIsNetworkAvailable();
            bool battery = opt.Battery && Forms.SystemInformation.PowerStatus.PowerLineStatus == Forms.PowerLineStatus.Offline;
            bool pressure = me.WorkingSet64 > 1536L * 1048576;
            if (vm.Offline || vm.Suspended || battery || pressure)
            {
                if (!vm.Paused) { autoPaused = true; vm.Pause(true, automatic:true); }
                vm.Message = vm.Offline ? "WAITING_FOR_NETWORK" : pressure ? "PAUSED · memory pressure" : "PAUSED · power";
            }
            else if (autoPaused) { autoPaused = false; if (browser.Host?.Current == vm.Active?.Route) vm.Pause(false, automatic:true); else vm.Message = "Check the original conversation before resuming"; }
        }
        if (IsVisible) Update();
    }
    async void OpenBrowser(string? url = null)
    {
        try
        {
            browser.Show(); browser.WindowState = WindowState.Normal; browser.Activate();
            if (browser.Host?.Ready != true) await browser.Start(url == null);
            if (!browser.Busy && Token.Thread(url) != null) browser.Host!.View.CoreWebView2.Navigate(url!);
        }
        catch { vm.Message = "WebView2 unavailable. Try a local export."; Update(); }
    }
    void Web()
    {
        Section("Connect privately", "নিজস্ব ব্রাউজারে লগইন", Note(L("Sign in personally, open a conversation and choose Select conversation. Opening unread messages may trigger read receipts.", "নিজে লগইন করে চ্যাট খুলে ‘Select conversation’ চাপুন। চ্যাট খুললে পঠিত দেখাতে পারে।")),
        Row(B(L("Open Messenger", "মেসেঞ্জার খুলুন"), () => OpenBrowser(), true), B(L("Reopen selected", "বাছা চ্যাট খুলুন"), () => OpenBrowser(vm.Selected)), B(L("Reload", "রিফ্রেশ"), () => { if (!browser.Busy) browser.Host?.View.Reload(); })));
        Section("Browser compatibility", "ব্রাউজার সমর্থন", Note(L("Use only where permitted. If sign-in or automation is unavailable, use the Chrome extension or analyze an export. This app cannot control external browsers.", "শুধু অনুমোদিত চ্যাট ব্যবহার করুন। লগইন না হলে Chrome এক্সটেনশন বা স্থানীয় এক্সপোর্ট ব্যবহার করুন।")),
        Row(B("FirstChat · Chrome", () => External("https://github.com/arafatislam41/FirstChat")), B(L("Local files", "স্থানীয় ফাইল"), () => Go(2))));
    }
    void Begin(string mode, string? date = null, string? words = null, bool enqueue = false, string? id = null)
    {
        if (string.IsNullOrWhiteSpace(vm.Selected)) { vm.Message = "WAITING_FOR_CONVERSATION"; OpenBrowser(); return; }
        var job = new Job(vm.Selected, mode, id, date, words);
        if (enqueue) { vm.Message = vm.Enqueue(job) ? "Queued" : "Already queued or queue full"; Go(7); return; }
        _ = Launch(job);
    }
    async Task Launch(Job job, string[]? files = null, string self = "", bool queued = false)
    {
        if (vm.Running || launching) { vm.Message = "One active task at a time"; Update(); return; }
        launching = true;
        Checkpoint? result = null;
        try
        {
            if (new DriveInfo(Path.GetPathRoot(Paths.Root)!).AvailableFreeSpace < 64L * 1024 * 1024)
            {
                vm.Message = L("Low disk space. Free space before scanning.", "ডিস্কে জায়গা কম। আগে কিছু জায়গা খালি করুন।");
                return;
            }
            if (files == null)
            {
                if (Token.Thread(job.Route) != job.Route || string.IsNullOrWhiteSpace(job.Route)) throw new InvalidOperationException();
                browser.Busy = true; vm.Message = "INITIALIZING"; Update();
                if (browser.Host?.Ready != true) { browser.ShowActivated = false; browser.Show(); await browser.Start(false); browser.Hide(); browser.ShowActivated = true; }
                var h = browser.Host!;
                if (h.Current != job.Route)
                {
                    h.View.CoreWebView2.Navigate(job.Route);
                    for (int i = 0; i < 60 && h.Current != job.Route && !waitingExit; i++) await Task.Delay(500);
                }
                if (h.Current != job.Route || waitingExit) { vm.Message = "WAITING_FOR_LOGIN · Reopen the selected conversation"; return; }
                bool found = false;
                for (int retry = 0; retry < 40 && h.Current == job.Route && !waitingExit; retry++)
                {
                    try { await h.MoveAsync(job.Route, "check", default); found = true; break; } catch (CoverageException) { await Task.Delay(500); }
                }
                if (!found || waitingExit) { vm.Message = "WAITING_FOR_CONVERSATION · Open the selected conversation"; return; }
            }
            if (opt.Awake) { SetThreadExecutionState(0x80000001); awake = true; }
            autoPaused = false;
            var task = vm.Run(job, browser.Host, files, self);
            Go(job.Mode is "Count" or "Scroll" or "Update" ? 0 : 7); result = await task;
            // One fresh controller after browser failure. Only resume a validated
            // checkpoint on the selected thread and never restart a cancelled job.
            if (result is {State:"STALLED", Mode:"Count", Previous.Length:>0} &&
                browser.Host?.NeedsRestart == true && vm.Selected == job.Route && !waitingExit &&
                !vm.UserPaused && !exiting && !job.LogText)
            {
                vm.Message = L("Reopening the saved conversation", "সংরক্ষিত চ্যাট আবার খোলা হচ্ছে");
                await browser.Start(false);
                var fresh = browser.Host;
                if (fresh.Ready && vm.Selected == job.Route)
                {
                    fresh.View.CoreWebView2.Navigate(job.Route);
                    for(int i=0;i<40 && fresh.Current!=job.Route && !waitingExit;i++) await Task.Delay(500);
                    if (!waitingExit && fresh.Current==job.Route && vm.Selected==job.Route)
                        result = await vm.Run(job with {Id=result.Id}, fresh, null, "");
                }
            }
            if (opt.Notify && result != null && !exiting) tray.ShowBalloonTip(4000, "FirstChat Desktop", StateLabel(result.State) + " · " + L("Open to review coverage", "ফলাফল দেখুন"), Forms.ToolTipIcon.Info);
        }
        catch (Exception e) { Paths.Log("launch_" + e.GetType().Name); vm.Message = "Browser unavailable. Reopen the original chat."; }
        finally
        {
            if (awake) { SetThreadExecutionState(0x80000000); awake = false; }
            launching = false; browser.Busy = false;
            if (queued)
            {
                if (result != null && result.State is "COMPLETED" or "EARLIEST_ACCESSIBLE_MESSAGE" or "TARGET_REACHED" or "PARTIALLY_COMPLETED") vm.Queue.Remove(job);
                else vm.QueuePaused = true;
                vm.Persist();
            }
            Update();
            if (waitingExit) Exit();
            else if (page is 0 or 7) Go(page);
        }
        if (!vm.QueuePaused && !waitingExit && vm.Queue.Count > 0) RunQueue();
    }
    void RunQueue() { vm.QueuePaused = false; if (vm.Running) vm.Pause(false); else if (!launching && vm.Queue.Count > 0) _ = Launch(vm.Queue[0], queued: true); }
    void ResumeFrom(Checkpoint s)
    {
        if (vm.Running || launching) return;
        if (s.Mode == "Hybrid") { vm.Message=L("Reopen the original import to combine again.","মূল ইমপোর্ট বেছে আবার মেলান।"); Update(); return; }
        if (s.Mode == "Import" || s.Mode == "Live") { vm.Message = "Select the export or run a fresh live count"; Update(); return; }
        vm.Selected = s.Thread; vm.Persist(); Begin(s.Mode, id: s.Id);
    }
    void ResumeLast()
    {
        var c = vm.History.FirstOrDefault(x => (x.Mode is "Count" or "Scroll") && x.State != "COMPLETED" && (string.IsNullOrEmpty(vm.Selected) || x.Thread == vm.Selected));
        if (c != null) ResumeFrom(c); else { vm.Message = L("No compatible unfinished scan", "অসমাপ্ত গণনা নেই"); Update(); }
    }
    void ShowLog(string id)
    {
        if (vm.Running || !Confirm("Display locally stored message text on this screen?")) return;
        int offset = 0;
        var content = new TextBox { IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Height = 380 };
        var view = new Window { Owner = this, Title = "FirstChat · Local text", Width = 700, Height = 510, Background = Bg };
        void Load(int n)
        {
            using var db = vm.Open();
            var rows = db.Messages(id, n);
            if (rows.Length == 0 && n > 0) return;
            offset = n;
            content.Text = rows.Length == 0 ? L("No saved text", "সংরক্ষিত লেখা নেই") : string.Join("\n\n—\n\n", rows);
        }
        Load(0);
        view.Content = Stack(content, Row(B("←", () => Load(Math.Max(0, offset - 25))), B("→", () => Load(offset + 25)),
            B(L("Delete log", "লগ মুছুন"), () => { if (Confirm("Remove this session’s saved text?")) { using var db = vm.Open(); db.DeleteMessages(id); vm.Refresh(); if(vm.Last?.Id==id)vm.Last=db.Read(id); view.Close(); } })));
        view.ShowDialog();
    }
    void Counting()
    {
        var logNext = new CheckBox { Content = L("Save text for this count or import", "এই গণনা বা ইমপোর্টের লেখা রাখুন"), Foreground = Text };
        var catchUp = new CheckBox { Content = L("After a full recount, check once for new messages", "পূর্ণ গণনা শেষে একবার নতুন বার্তা যাচাই করুন"), Foreground = Text };
        bool Logging() { bool chosen = logNext.IsChecked == true; logNext.IsChecked = false; return chosen; }
        var room = new DriveInfo(Path.GetPathRoot(Paths.Root)!).AvailableFreeSpace / 1073741824.0;
        Add(Note($"{Label(vm.Selected ?? "")}   ·   {room:F1} GB {L("free", "ফাঁকা")}   ·   {L("Text logging starts off", "লেখার লগ শুরুতে বন্ধ")}"));
        void CountNow(string mode)
        {
            if (string.IsNullOrEmpty(vm.Selected)) { OpenBrowser(); return; }
            _ = Launch(new Job(vm.Selected, mode, LogText: Logging(), CatchUp: mode == "Count" && catchUp.IsChecked == true));
        }
        Section("Optional encrypted text", "ঐচ্ছিক এনক্রিপ্টেড লেখা",
            Note(L("Off by default. Only the next count or import. Windows account protection. No audio or media downloads.", "শুধু পরের গণনা বা ইমপোর্টে লেখা রাখবে। অডিও বা মিডিয়া ডাউনলোড হবে না।")),
            logNext, catchUp);
        Section("Count accessible messages", "প্রাপ্ত বার্তা গণনা", Note(L("Full recount fixes the newest message at the start. Voice notes count once. Calls are events. After completion use Update new messages for later arrivals. Live count reads only loaded records.", "গণনা শুরুর পর আসা বার্তা শেষে ‘নতুন বার্তা গণনা’ দিয়ে যোগ করুন। ভয়েস নোট একবার গোনা হয়। কল বার্তা নয়। লাইভ গণনায় শুধু লোড করা বার্তা ধরা হয়।")),
        Row(B(L("Start full recount", "পূর্ণ গণনা শুরু"), () => CountNow("Count"), true), B(L("Live count", "লাইভ গণনা"), () => CountNow("Live")), B(L("Add to queue", "তালিকায় যোগ"), () => Begin("Count", enqueue: true)), B(L("Choose chat", "চ্যাট বাছুন"), () => OpenBrowser())));
        var prior = vm.History.FirstOrDefault(x => x.Thread == vm.Selected && (x.Mode is "Count" or "Hybrid") && x.State == "COMPLETED");
        var update = B(L("Update new messages", "নতুন বার্তা গণনা"), () => Begin("Update", id: prior!.Id)); update.IsEnabled = prior != null;
        Section("Continue safely", "সংরক্ষিত কাজ", Note(L("Resume verifies the last saved messages before adding anything. If IDs cannot be verified, counting stops. Recount to check older edits.", "শেষ সংরক্ষিত বার্তাগুলোর আইডি না মেলা পর্যন্ত গণনা বাড়বে না। মিল না পেলে কাজ থামবে। পুরোনো পরিবর্তন দেখতে পূর্ণ গণনা করুন।")), Row(B(L("Continue incomplete scan", "অসমাপ্ত গণনা চালান"), ResumeLast), update));
        var self = new TextBox { MaxLength = 180 };
        Section("Optional local analysis", "ঐচ্ছিক স্থানীয় বিশ্লেষণ", Note(L("One conversation per import. Enter your sender name as it appears in the export, or leave blank. Use readable JSON or a ZIP containing message_1.json, etc.", "একটি চ্যাটের JSON, ফোল্ডার বা ZIP নিন। নিজের পাঠানো বার্তা শনাক্ত করতে এক্সপোর্টের নামটি লিখুন।")), self, Row(B("JSON / ZIP", () =>
        {
            var d = new OpenFileDialog { Filter = "Messenger|*.json;*.zip", Multiselect = true }; if (d.ShowDialog() == true) _ = Launch(new("local", "Import", LogText: Logging()), d.FileNames, self.Text);
        }), B(L("Folder", "ফোল্ডার"), () => { var d = new OpenFolderDialog(); if (d.ShowDialog() == true) _ = Launch(new("local", "Import", LogText: Logging()), [d.FolderName], self.Text); })));
    }
    void Finder(bool date)
    {
        var modes = new[] { "smart", "deep", "exhaustive", "custom", "quick" };
        var choice = new ComboBox { ItemsSource = modes, SelectedIndex = opt.Search };
        var words = new TextBox { Text = opt.Words, AcceptsReturn = true, Height = 88, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxLength = 8000 };
        var day = new DatePicker { SelectedDate = DateTime.Today, DisplayDateEnd = DateTime.Today, Margin = new(0, 5, 0, 10) };
        void Start(bool queue) { opt.Words = words.Text; opt.Search = choice.SelectedIndex; vm.Persist(); if (date && !day.SelectedDate.HasValue) return; Begin(date ? "target-date" : modes[choice.SelectedIndex], date ? day.SelectedDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) : null, words.Text, queue); }
        Section(date ? "Choose a date" : "Search strategy", date ? "তারিখ বাছুন" : "খোঁজার পদ্ধতি", date ? day : choice,
        Note(L("Each keyword needs an explicit end signal before advancing. Dates require visible timestamps.", "প্রতিটি শব্দের ফল শেষ হওয়ার প্রমাণ না পেলে সার্চ অপেক্ষা করে। সময়ের প্রমাণ না পেলে তারিখ যাচাই হয় না।")),
        T(L("Custom keywords · one per line", "নিজের শব্দ · প্রতি লাইনে একটি")), words,
        Row(B(L("Start search", "সার্চ শুরু"), () => Start(false), true), B(L("Queue search", "সার্চ যোগ"), () => Start(true)), B(L("Sequential scroll", "ধারাবাহিক স্ক্রল"), () => Begin("Scroll"))));
    }
    Checkpoint? TaskSession => vm.Running || vm.Last?.Mode=="Import" || vm.Last?.Thread==vm.Selected
        ? vm.Last ?? vm.DashboardSession() : vm.DashboardSession();

    void Tasks()
    {
        var shown = TaskSession;
        Cards(shown,true);
        var controls=Row();
        if (vm.Running)
        {
            controls.Children.Add(B(L("Pause","বিরতি"),()=>{vm.Pause(true);Update();}));
            controls.Children.Add(B(L("Resume","চালু"),()=>{vm.Pause(false);Update();}));
            controls.Children.Add(B(L("Stop & save","থামিয়ে সেভ করুন"),vm.Cancel));
            if (vm.Active?.Mode is "custom" or "smart" or "quick" or "deep" or "exhaustive")
                controls.Children.Add(B(L("Retry keyword","পুনরায় চেষ্টা"),()=>vm.RetryRequested=true));
        }
        else if (shown is {Mode:"Count" or "Scroll",State:not "COMPLETED"})
        {
            var retry=B(shown.State=="STALLED" || shown.Review!=null
                ? L("Verify and resume","যাচাই করে চালান") : L("Resume scan","আবার চালান"),()=>ResumeFrom(shown),true);
            retry.Name="ResumeSavedScan";
            controls.Children.Add(retry);
        }
        controls.Children.Add(B(L("Minimize to tray","ট্রেতে রাখুন"),HideAll));
        controls.Children.Add(B(L("Browser","ব্রাউজার"),()=>OpenBrowser()));
        if (shown!=null) controls.Children.Add(B(L("Details","বিস্তারিত"),()=>{vm.Viewing=shown.Id;Go(5);}));
        controls.Children.Add(B(L("Diagnostics","ডায়াগনস্টিক"),SaveDiagnostics));
        taskInfo = new(T("—"), T("—"), T("—"), T("—"));
        Section(vm.Active?.Mode ?? "Progress", vm.Active?.Mode ?? "অগ্রগতি",
        Even(2, Stack(Note(L("Oldest available", "পুরোনো তারিখ")), taskInfo.Old), Stack(Note(L("Elapsed", "সময়")), taskInfo.Time), Stack(Note(L("Added in last minute", "শেষ মিনিটে যোগ")), taskInfo.Rate), Stack(Note(L("Last progress", "শেষ অগ্রগতি")), taskInfo.Last)),
        controls);
        quality = Note(""); Section("Coverage checks", "গণনার যাচাই", quality);
        Section("Processing queue", "কাজের তালিকা", Note(L("One browser task at a time. An interrupted task pauses the queue.", "এক সময়ে একটি কাজ। ব্যর্থ হলে তালিকা থামবে।")), Row(B(L("Run queue", "তালিকা চালান"), RunQueue, true), B(L("Pause queue", "তালিকা থামান"), () => { vm.QueuePaused = true; vm.Pause(true); }), B(L("Resume unfinished", "অসমাপ্ত কাজ"), ResumeLast)));
        foreach (var j in vm.Queue.ToList())
        {
            void Move(int d) { if (vm.Active == j || launching) return; int i = vm.Queue.IndexOf(j); vm.Queue.Remove(j); if (d != 0) vm.Queue.Insert(Math.Clamp(i + d, 0, vm.Queue.Count), j); vm.Persist(); Go(7); }
            Add(Box(Row(T(j.Label + "   "), B("↑", () => Move(-1)), B("↓", () => Move(1)), B(L("Remove", "সরান"), () => Move(0))), null, 10));
        }
    }
    void SaveDiagnostics()
    {
        var dialog = new SaveFileDialog { Filter = "JSON|*.json", FileName = "FirstChat-health.json" };
        if (dialog.ShowDialog(this)!=true) return;
        try
        {
            var s=TaskSession;
            var review=s?.LastReview;
            var data = new { version="1.0.1-beta.1", s?.State, s?.Awaiting, s?.Gaps, s?.Recovered, s?.Restarts, s?.History,
                LastReview=review==null ? null : new {review.Matched,review.Expected,review.Missing,review.Extra,Reason=review.Reason.ToString()},
                s?.Corrections, s?.Batches, s?.Seconds, s?.Balanced, s?.Protocol, vm.Offline, vm.Suspended };
            File.WriteAllText(dialog.FileName,JsonSerializer.Serialize(data, new JsonSerializerOptions{WriteIndented=true}));
            vm.Message=L("Health report saved", "ডায়াগনস্টিক রিপোর্ট রাখা হয়েছে");
        }
        catch { vm.Message=L("Could not save diagnostics", "রিপোর্ট রাখা যায়নি"); }
        Update();
    }
    static void External(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
}
