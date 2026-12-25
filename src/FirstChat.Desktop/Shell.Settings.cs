using Microsoft.Win32;
namespace FirstChat;

public sealed partial class Shell
{
    CheckBox Toggle(string text, bool value, Action<bool> save)
    {
        var c = new CheckBox { IsChecked = value, Content = text, Foreground = Text, Margin = new(0, 6, 0, 6) };
        c.Click += (_, _) => { try { save(c.IsChecked == true); vm.Persist(); } catch { c.IsChecked = value; vm.Message = "Could not save setting"; Update(); } };
        return c;
    }
    ComboBox Choice(string[] items, int index, Action<int> set)
    {
        var c = new ComboBox { ItemsSource = items, SelectedIndex = index };
        c.SelectionChanged += (_, _) => { set(c.SelectedIndex); vm.Persist(); }; return c;
    }
    void Settings()
    {
        Section("Appearance", "পরিবেশ", Choice([L("System", "সিস্টেম"), L("Light", "হালকা"), L("Dark", "গাঢ়")], opt.Theme, i => { opt.Theme = i; Go(9); }),
        Toggle(L("Send private tray notifications", "নোটিফিকেশন দিন"), opt.Notify, x => opt.Notify = x),
        Toggle(L("Close or minimize to tray", "ট্রেতে রাখুন"), opt.Tray, x => opt.Tray = x),
        Toggle(L("Launch at Windows sign-in", "উইন্ডোজে লগইনে খুলুন"), opt.Startup, x =>
        {
            using var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if (x) k.SetValue("FirstChatDesktop", "\"" + Environment.ProcessPath + "\""); else k.DeleteValue("FirstChatDesktop", false); opt.Startup = x;
        }));
        Section("Processing · next task", "পরবর্তী কাজ", Choice(["Eco", "Balanced", "Performance"], opt.Speed, i => opt.Speed = i),
        Toggle(L("Check stable pages sooner (experimental, Balanced / Performance)", "স্থিতিশীল পেজ দ্রুত পরীক্ষা করুন (পরীক্ষামূলক, Balanced / Performance)"), opt.EarlyPoll, x => opt.EarlyPoll = x),
        Toggle(L("Pause browser tasks on battery", "ব্যাটারিতে বিরতি দিন"), opt.Battery, x => opt.Battery = x),
        Toggle(L("Prevent sleep while processing", "কাজের সময় স্লিপ বন্ধ রাখুন"), opt.Awake, x => opt.Awake = x),
        Note(L("Checkpoints are written after each accepted batch. An interrupted task needs your confirmation to resume.", "প্রতি ব্যাচে অগ্রগতি সংরক্ষিত হয়। পুনরায় চালাতে Resume চাপুন।")),
        Row(B(L("Keywords", "কীওয়ার্ড"), () => Go(3)), B(L("Browser", "ব্রাউজার"), () => Go(1)), B(L("Privacy", "গোপনীয়তা"), () => Go(10))));
        var notes = T("");
        Section("Updates", "আপডেট", Toggle(L("Include beta releases", "বেটা সংস্করণ দেখুন"), opt.Beta, x => opt.Beta = x), B(L("Check GitHub", "আপডেট দেখুন"), async () =>
        {
            try
            {
                notes.Text = "Checking GitHub…"; var r = await ReleaseInfo.Check(opt.Beta);
                if (r == null) { notes.Text = "No newer package with a SHA-256 digest found."; return; }
                notes.Text = r.Tag + "\n" + r.Notes[..Math.Min(r.Notes.Length, 2000)];
                if (!Confirm("Download " + r.Tag + " from GitHub?")) return;
                var path = await r.Download(new Progress<int>(p => notes.Text = $"Download   {p}%"));
                notes.Text = "SHA-256 verified against GitHub. Publisher signature not verified.";
                if (!vm.Running && Confirm("Launch the downloaded installer? Publisher signature not verified.")) { External(path); Exit(); }
            }
            catch { notes.Text = "Update service unavailable or validation failed. Nothing installed."; }
        }), notes);
    }
    async Task ResetProfile(bool all)
    {
        if (vm.Running || launching || !Confirm(all ? "Clear local scan history, settings, queue and browser session?" : "Sign out locally and clear browser data?")) return;
        try
        {
            if (browser.Host?.Ready != true) { browser.ShowActivated = false; browser.Show(); await browser.Start(false); browser.Hide(); browser.ShowActivated = true; }
            await browser.Host!.View.CoreWebView2.Profile.ClearBrowsingDataAsync();
            browser.Host.View.CoreWebView2.Navigate("about:blank");
            vm.Selected = null; vm.Queue.Clear(); vm.Persist();
            if (all) { Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)?.DeleteValue("FirstChatDesktop", false); using var s = vm.Open(); s.Clear(true); Exit(); return; }
            vm.Message = "Browser data cleared"; Update();
        }
        catch { vm.Message = "Unable to clear the browser. Close other FirstChat windows and try again."; Update(); }
    }
    async Task HistoryFile(bool restore)
    {
        if (vm.Running || launching) return;
        FileDialog dialog = restore ? new OpenFileDialog() :
            new SaveFileDialog { FileName = $"FirstChat-{DateTime.Now:yyyyMMdd-HHmmss}.fchistory" };
        dialog.Filter = "FirstChat history|*.fchistory";
        if (dialog.ShowDialog(this) != true) return;
        if (restore && !Confirm(L("Add missing scans from your own backup? Existing sessions will be preserved.",
            "নিজের ব্যাকআপ থেকে অনুপস্থিত কাজগুলো ফেরাবেন? বর্তমান ফল অক্ষত থাকবে।"))) return;
        try
        {
            launching = true;
            layout.IsEnabled = false;
            string file = dialog.FileName;
            int count = await Task.Run(() => { using var db = vm.Open(); return restore ? db.RestoreHistory(file) : db.BackupHistory(file); });
            vm.Refresh();
            vm.Message = (restore ? L("Scans restored", "ফেরানো কাজ") : L("Scans backed up", "ব্যাকআপ করা কাজ")) + " · " + count;
        }
        catch { vm.Message = L("History operation failed. Choose a new filename or a valid backup from this Windows user.", "নতুন ফাইলের নাম বা এই Windows ব্যবহারকারীর সঠিক ব্যাকআপ বাছুন।"); }
        finally { launching = false; layout.IsEnabled = true; Update(); }
    }
    void Privacy()
    {
        Section("Privacy on this PC", "এই পিসিতে গোপনীয়তা", Note(L("Conversation routes and checkpoints use Windows data protection. Text logging is off by default. Opt-in logs use Windows protection. The browser maintains its own cache. Reports you export remain on disk.", "চ্যাটের ঠিকানা ও চেকপয়েন্ট Windows সুরক্ষায় থাকে। অনুমতি দিলে Windows সুরক্ষায় বার্তার লেখা রাখা হয়। ব্রাউজারের ক্যাশ ও আপনার রিপোর্ট আলাদা।")),
        Toggle(L("Save participant names for new scans using Windows protection", "নতুন স্ক্যানে সুরক্ষিতভাবে নাম রাখুন"), opt.Names, x => opt.Names = x),
        Note(L("Scan retention at next launch", "পরের বার চালুর সময় সংরক্ষণের মেয়াদ")), Choice(["7 days", "30 days", "90 days", "Keep until removed"], Array.IndexOf(new[] { 7, 30, 90, 0 }, opt.Days), i => opt.Days = new[] { 7, 30, 90, 0 }[i]));
        Section("History backup", "ইতিহাসের ব্যাকআপ",
            Note(L("Includes metadata and protected text logs. Keep the file private. Restore on this Windows account. Browser data and settings are excluded.",
                "মেটাডেটা ও সুরক্ষিত লেখার লগ থাকবে। ফাইলটি ব্যক্তিগত রাখুন। একই Windows অ্যাকাউন্টে ফেরাতে পারবেন। ব্রাউজার ও সেটিংস বাদ থাকবে।")),
            Row(B(L("Save backup", "ব্যাকআপ রাখুন"), async () => await HistoryFile(false)),
                B(L("Restore missing scans", "অনুপস্থিত কাজ ফেরান"), async () => await HistoryFile(true))));
        Section("Local controls", "স্থানীয় নিয়ন্ত্রণ", Row(B(L("Clear all history", "ইতিহাস মুছুন"), () =>
        {
            if (vm.Running || launching || !Confirm("Delete all results and checkpoints on this PC?")) return; using var db = vm.Open(); db.Clear(); vm.Refresh(); vm.Last = null; vm.Viewing = null; vm.Message = "History cleared"; Go(10);
        }), B(L("Sign out & clear browser", "লগআউট ও ব্রাউজার পরিষ্কার"), async () => await ResetProfile(false)), B(L("Reset data & exit", "ডেটা মুছে প্রস্থান"), async () => await ResetProfile(true))));
    }
    void About()
    {
        Section("FirstChat Desktop", "ফার্স্টচ্যাট ডেস্কটপ", T("v1.0.0-beta.5   ·   Windows x64   ·   MIT", 16, Accent, true),
        Note("Md. Arafat Islam   /   arafatislam41"), Note(L("Independent application. Not affiliated with Meta. Use only with permission. The earliest available record may not be the first ever sent.", "এটি Meta-এর পণ্য নয়। অনুমোদিত চ্যাট ব্যবহার করুন। প্রাপ্ত প্রথম বার্তাটি প্রকৃত প্রথম বার্তা নাও হতে পারে।")),
        B(L("Open data folder", "ডেটা ফোল্ডার"), () => External(Paths.Root)));
    }
}
