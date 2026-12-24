using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace FirstChat;

public sealed partial class Shell : Window
{
    readonly Coordinator vm; readonly Options opt;
    readonly DispatcherTimer clock = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly Forms.NotifyIcon tray = new(); readonly Process me = Process.GetCurrentProcess();
    readonly MessengerWindow browser;
    readonly StackPanel body = new();
    readonly ScrollViewer scroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    readonly Grid layout = new();
    bool dark, exiting, waitingExit;
    int page; long cpuTicks, ticks;
    string metrics = ""; TextBlock? message, resource, status, address;
    TextBlock[] figures = []; BlockData? taskInfo; TextBlock? quality;
    record BlockData(TextBlock Old, TextBlock Time, TextBlock Rate, TextBlock Last);
    string L(string en, string bn) => opt.Bangla ? bn : en;
    static SolidColorBrush Ink(string color) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color)); b.Freeze(); return b; }
    Brush Bg => Ink(dark ? "#0D1824" : "#F2F6FA");
    Brush Card => Ink(dark ? "#172638" : "#FFFFFF");
    Brush Line => Ink(dark ? "#293E53" : "#DFE7EF");
    Brush Text => Ink(dark ? "#F2F7FF" : "#122A41");
    Brush Muted => Ink(dark ? "#B0C4D8" : "#506782");
    Brush Accent => Ink(dark ? "#43DAC9" : "#006F70");
    TextBlock T(string value, double size = 14, Brush? color = null, bool bold = false) => new()
    {
        Text = value,
        Foreground = color ?? Text,
        FontSize = size,
        FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
        TextWrapping = TextWrapping.Wrap,
        VerticalAlignment = VerticalAlignment.Center
    };
    static StackPanel Stack(params UIElement[] items) { var p = new StackPanel(); foreach (var x in items) p.Children.Add(x); return p; }
    static WrapPanel Row(params UIElement[] items) { var p = new WrapPanel(); foreach (var x in items) p.Children.Add(x); return p; }
    static UniformGrid Even(int cols, params UIElement[] items) { var p = new UniformGrid { Columns = cols }; foreach (var x in items) p.Children.Add(x); return p; }
    Border Box(UIElement item, Brush? bg = null, int pad = 19) => new() { Child = item, CornerRadius = new(15), Padding = new(pad), Margin = new(0, 0, 12, 14), Background = bg ?? Card, BorderBrush = bg ?? Line, BorderThickness = new(1) };
    Button B(string text, Action onClick, bool primary = false)
    {
        var b = new Button { Content = text, HorizontalContentAlignment = HorizontalAlignment.Center, Foreground = primary ? Brushes.White : Text, Padding = new(15, 8, 15, 8), Margin = new(0, 4, 8, 4), Background = primary ? Ink("#007A77") : Card, BorderBrush = primary ? Ink("#007A77") : Line };
        b.Click += (_, _) => onClick(); return b;
    }
    TextBlock Note(string word) { var t = T(word, 13, Muted); t.Margin = new(0, 6, 0, 10); return t; }
    void Add(params UIElement[] items) { foreach (var e in items) body.Children.Add(e); }
    void Section(string a, string b, params UIElement[] children)
    {
        var h = T(L(a, b), 18, null, true); h.Margin = new(0, 0, 0, 9);
        Add(Box(Stack([h, .. children])));
    }
    string[] titles => opt.Bangla ? ["ড্যাশবোর্ড", "মেসেঞ্জার", "বার্তা গণনা", "প্রথম বার্তা", "তারিখ খুঁজুন", "পরিসংখ্যান", "ইতিহাস", "কাজের তালিকা", "রিপোর্ট", "সেটিংস", "গোপনীয়তা", "পরিচিতি"] : ["Dashboard", "Messenger", "Message counter", "First message", "Jump to date", "Analytics", "History", "Task manager", "Reports", "Settings", "Privacy & data", "About"];
    readonly string[] glyphs = ["\uE80F", "\uE8F2", "\uE8EF", "\uE721", "\uE787", "\uE9D2", "\uE81C", "\uE8FD", "\uE9F9", "\uE713", "\uE72E", "\uE946"];
    public Shell(Coordinator model)
    {
        vm = model; opt = vm.Settings; DataContext = vm;
        browser = new(Paths.Root, opt.Bangla);
        browser.Changed += s => { vm.BrowserStatus = s; Update(); };
        browser.Picked += route => { vm.Selected = route; vm.Persist(); vm.Message = L("Selected. Choose an operation.", "চ্যাট বাছাই হয়েছে। কাজ বেছে নিন।"); browser.Hide(); Restore(); Go(2); };
        Title = "FirstChat Desktop"; FontFamily = new("Segoe UI Variable Text, Segoe UI, Nirmala UI"); FontSize = 14; UseLayoutRounding = true;
        Icon = BitmapFrame.Create(new Uri("pack://application:,,,/FirstChat.ico"));
        Width = Math.Min(1190, SystemParameters.WorkArea.Width); Height = Math.Min(810, SystemParameters.WorkArea.Height);
        MinWidth = Math.Min(780, SystemParameters.WorkArea.Width); MinHeight = Math.Min(550, SystemParameters.WorkArea.Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/Theme.xaml") });
        scroll.Content = body; Content = layout; body.Margin = new(28, 23, 16, 25);
        InitTray(); clock.Tick += (_, _) => Tick(); clock.Start();
        SystemEvents.PowerModeChanged += Power;
        Closing += (_, e) => { if (!exiting) { e.Cancel = true; if (opt.Tray) HideAll(); else Exit(); } };
        StateChanged += (_, _) => { if (WindowState == WindowState.Minimized && opt.Tray) HideAll(); };
        Closed += (_, _) => { clock.Stop(); SystemEvents.PowerModeChanged -= Power; tray.Visible = false; tray.Dispose(); browser.CanExit = true; browser.Close(); me.Dispose(); Application.Current.Shutdown(); };
        Go(0);
    }
    void Go(int index)
    {
        page = index; dark = SystemParameters.HighContrast ? SystemColors.WindowColor.R < 120 : opt.Theme == 2 || opt.Theme == 0 && Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is int v && v == 0;
        Background = layout.Background = Bg; layout.Children.Clear(); layout.ColumnDefinitions.Clear(); layout.ColumnDefinitions.Add(new() { Width = new GridLength(224) }); layout.ColumnDefinitions.Add(new());
        var nav = new StackPanel { Margin = new(13, 20, 13, 18) };
        var brand = Row(new Image { Source = new BitmapImage(new Uri("pack://application:,,,/Brand.png")), Width = 40, Height = 40, Margin = new(4, 1, 10, 0) }, Stack(T("FirstChat", 20, Brushes.White, true), T("DESKTOP   /   BETA 4", 10, Ink("#87D9D2"), true)));
        brand.Margin = new(3, 0, 0, 16); nav.Children.Add(brand);
        for (int i = 0; i < titles.Length; i++)
        {
            if (i is 0 or 5 or 9)
            {
                var group = T(i == 0 ? L("WORKSPACE", "ওয়ার্কস্পেস") : i == 5 ? L("INSIGHTS", "বিশ্লেষণ") : L("PREFERENCES", "পছন্দ"), 10, Ink("#91ABC1"), true); group.Margin = new(13, 14, 0, 6); nav.Children.Add(group);
            }
            int target = i; bool selected = i == page;
            var b = B(titles[i], () => Go(target));
            b.HorizontalContentAlignment = HorizontalAlignment.Left; b.FontSize = 14; b.Margin = new(0, 1, 0, 1); b.Padding = new(12, 6, 5, 6);
            b.BorderBrush = Brushes.Transparent; b.Background = selected ? Ink("#116769") : Brushes.Transparent;
            var symbol = T(glyphs[i], 16, selected ? Brushes.White : Ink("#9EBBD2")); symbol.FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"); symbol.Margin = new(0, 0, 13, 0);
            b.Content = Row(symbol, T(titles[i], 14, selected ? Brushes.White : Ink("#D3E1F0"), selected));
            System.Windows.Automation.AutomationProperties.SetName(b, titles[i]); nav.Children.Add(b);
        }
        var rail = new ScrollViewer { Background = Ink("#10253B"), Content = nav, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        layout.Children.Add(rail); Grid.SetColumn(scroll, 1); layout.Children.Add(scroll);
        body.Children.Clear(); scroll.ScrollToTop(); figures = []; taskInfo = null; quality = null;
        var heading = new DockPanel { Margin = new(0, 0, 12, 17) };
        var lang = B(L("বাংলা", "English"), () => { opt.Bangla = !opt.Bangla; vm.Persist(); Go(page); }); DockPanel.SetDock(lang, Dock.Right); heading.Children.Add(lang);
        heading.Children.Add(Stack(T("FIRSTCHAT   /   " + L("LOCAL WORKSPACE", "স্থানীয় ওয়ার্কস্পেস"), 10, Accent, true), T(titles[page], 28, null, true))); Add(heading);
        status = T("", 13, Accent, true); address = T("", 13, Muted); message = T("", 13, Text, true); resource = T("", 12, Muted);
        Add(Box(Stack(Row(status, address), message), null, 13));
        switch (page) { case 0: Home(); break; case 1: Web(); break; case 2: Counting(); break; case 3: Finder(false); break; case 4: Finder(true); break; case 5: Insights(); break; case 6: History(); break; case 7: Tasks(); break; case 8: Reports(); break; case 9: Settings(); break; case 10: Privacy(); break; case 11: About(); break; }
        Add(resource); Update();
    }
    void Cards(Checkpoint? s, bool live = false)
    {
        var labels = new[] { L("Total messages", "মোট বার্তা"), L("Sent by you", "আপনার পাঠানো"), L("Received", "প্রাপ্ত"), L("Unknown", "অজানা") };
        var cells = labels.Select(_ => T("—", 24, null, true)).ToArray();
        Add(Even(4, labels.Select((l, i) => Box(Stack(T(l, 13, Muted), cells[i]), null, 14)).ToArray()));
        if (live) figures = cells; Fill(cells, s);
    }
    static void Fill(TextBlock[] cells, Checkpoint? s)
    {
        if (s == null || cells.Length < 4) return;
        long[] vals = [s.Total, s.Mine, s.Other, s.Unknown]; for (int i = 0; i < 4; i++) cells[i].Text = vals[i].ToString("N0");
    }
    void Home()
    {
        var hero = Stack(T(L("Your conversations, in numbers", "কথোপকথনের হিসাব"), 24, Brushes.White, true),
        T(L("Choose a chat to count its accessible history. Processing stays on this PC.", "চ্যাট বেছে নিয়ে গণনা শুরু করুন। বিশ্লেষণ এই পিসিতেই হয়।"), 14, Ink("#CCF3EE")));
        var actions = Row(B(L("Open Messenger", "মেসেঞ্জার খুলুন"), () => OpenBrowser(), true), B(L("Start counting", "গণনা শুরু"), () => Begin("Count")), B(L("Find first message", "প্রথম বার্তা"), () => Go(3)));
        actions.Margin = new(0, 14, 0, 0); hero.Children.Add(actions); Add(Box(hero, Ink("#10465A"), 23));
        Add(T(L("Latest activity", "সাম্প্রতিক কাজ"), 18, null, true), Note(L("Counts reflect the last available snapshot.", "সর্বশেষ সংরক্ষিত গণনা দেখানো হচ্ছে।")));
        Cards(vm.Last ?? vm.History.FirstOrDefault(), true);
        Add(Row(B(L("Analyze conversation", "বিশ্লেষণ"), () => Go(5)), B(L("Resume previous task", "আবার চালান"), ResumeLast), B(L("Task manager", "কাজের তালিকা"), () => Go(7))));
        var last = vm.History.FirstOrDefault(x => x.State == "COMPLETED");
        Add(Note(L("Last completed scan  ·  ", "সর্বশেষ সম্পন্ন  ·  ") + (last == null ? "—" : When(last))));
        History(3);
    }
    string When(Checkpoint s) => DateTimeOffset.FromUnixTimeSeconds(s.Updated).ToLocalTime().ToString("g");
    string Label(string route) => string.IsNullOrWhiteSpace(route) ? L("No chat selected", "চ্যাট বাছা হয়নি") : L("Chat ", "চ্যাট ") + Token.Hash(route)[..8];
    void History(int max = 200)
    {
        if (max > 3) Add(Row(B(L("Refresh", "রিফ্রেশ"), () => { vm.Refresh(); Go(6); }), B(L("Compare results", "তুলনা"), () => Go(8))));
        if (vm.History.Count == 0) { Section("No saved scans", "সংরক্ষিত গণনা নেই", Note(L("Select a conversation or analyze a local export to begin.", "প্রথমে চ্যাট বাছুন অথবা স্থানীয় এক্সপোর্ট বিশ্লেষণ করুন।"))); return; }
        foreach (var s in vm.History.Take(max))
        {
            var buttons = Row(B(L("Details", "বিস্তারিত"), () => { vm.Viewing = s.Id; Go(5); }));
            if (s.Mode != "Import")
            {
                buttons.Children.Add(B(L("Select", "বাছুন"), () => { if (vm.Running) return; vm.Selected = s.Thread; vm.Persist(); OpenBrowser(s.Thread); }));
                if (s.State != "COMPLETED" && s.Mode != "Live") buttons.Children.Add(B(L("Resume", "চালু"), () => ResumeFrom(s)));
            }
            if (max > 3)
            {
                if (s.Mode == "Import" && s.State == "COMPLETED")
                    buttons.Children.Add(B(L("Combine with selected", "বাছা চ্যাটে মেলান"), () =>
                    {
                        if (vm.Selected == null) { vm.Message = L("Select the matching chat first", "আগে একই চ্যাট বেছে নিন"); Update(); return; }
                        if (Confirm("Verify this export against the selected conversation? Only matching stable IDs can be combined."))
                            Begin("Hybrid", id: s.Id);
                    }));
                buttons.Children.Add(B(L("Text log", "লেখার লগ"), () => ShowLog(s.Id)));
            }
            if (max > 3) buttons.Children.Add(B(L("Remove", "সরান"), () => { if (vm.Running || !Confirm("Remove this local result and checkpoint?")) return; using var db = vm.Open(); db.Forget(s.Id); vm.Refresh(); vm.Viewing = null; vm.Last = null; Go(6); }));
            string checkpoint = s.Previous.Length == 0 ? "" :
                L("  ·  Oldest dated message ", "  ·  সবচেয়ে পুরোনো তারিখযুক্ত বার্তা ") + Date(s.Oldest);
            if (s.Protocol < 4)  checkpoint += L("  ·  Legacy checks", "  ·  আগের যাচাই পদ্ধতি");
            if (s.PendingCount > 0) checkpoint += $"  ·  {L("Pending","যাচাই বাকি")} {s.PendingCount}";
            Add(Box(Stack(T($"{Label(s.Thread)}     /    {s.Mode}    ·    {s.Total:N0}", 15, null, true), T($"{When(s)}     {StateLabel(s.State)}{checkpoint}", 12, Muted), buttons), null, 13));
        }
    }
    bool Confirm(string s) => MessageBox.Show(this, s, Title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    string StateLabel(string code) => code switch
    {
        "COMPLETED" => L("Accessible history checked", "প্রাপ্ত ইতিহাস যাচাই হয়েছে"),
        "STALLED" => L("Verification stopped", "যাচাই থেমেছে"),
        "PARTIALLY_COMPLETED" => L("Partial result", "আংশিক ফল"),
        "CANCELLED" => L("Stopped and saved", "থামিয়ে রাখা হয়েছে"),
        "RECOVERING" => L("Checking the saved position", "সংরক্ষিত অবস্থান যাচাই চলছে"),
        "LOADING_HISTORY" => L("Reading history", "ইতিহাস পড়া হচ্ছে"),
        "PROCESSING_MESSAGES" => L("Saving messages", "বার্তা সংরক্ষণ চলছে"),
        "WAITING_FOR_NETWORK" => L("Waiting for network", "ইন্টারনেটের অপেক্ষা"),
        "WAITING_FOR_CONVERSATION" => L("Open the original conversation", "আগের চ্যাট খুলুন"),
        "FAILED" => L("Interrupted", "কাজটি ব্যাহত হয়েছে"),
        "Not opened" => L("Browser closed","ব্রাউজার বন্ধ"),
        "Conversation" => L("Conversation", "কথোপকথন"),
        "Conversation available" => L("Conversation available", "চ্যাট পাওয়া গেছে"),
        _ => code
    };

    string StatusText(string text)
    {
        var parts=text.Split("  ·  ",2);
        if(parts.Length==1) return StateLabel(text);
        var detail=parts[1] switch
        {
            "Reading older history" => L(parts[1],"পুরোনো বার্তা খোঁজা হচ্ছে"),
            "Saving overlapping batch" or "Saved overlapping batch" => L(parts[1],"আগের বার্তা মিলিয়ে সেভ হয়েছে"),
            "Seeking saved boundary without adding records" => L(parts[1],"আগের অবস্থান না মেলা পর্যন্ত সংখ্যা স্থির থাকবে"),
            "Call in progress. Waiting without counting." => L(parts[1],"কলের কারণে গণনায় বিরতি"),
            "Verifying beginning" => L(parts[1],"প্রথম দিকের বার্তা মেলানো হচ্ছে"),
            "Checking nearby saved rows" => L(parts[1],"কাছের বার্তাগুলো মেলানো হচ্ছে"),
            "Unresolved late message. Resume to verify." => L(parts[1],"একটি বার্তা আবার যাচাই করতে একই কাজ চালান"),
            "Stopped and saved" => "",
            _ => parts[1]
        };
        return StateLabel(parts[0]) + (detail.Length==0 ? "" : "  ·  "+detail);
    }

    void Update()
    {
        if (message == null) return;
        status!.Text = StateLabel(vm.BrowserStatus) + "    "; address!.Text = Label(vm.Selected ?? "");
        message.Text = vm.Message switch { "Ready" => L("Ready", "প্রস্তুত"), "PAUSED" => L("Paused", "বিরতি"), "RUNNING" => L("Running", "চলছে"), _ => StatusText(vm.Message) }; resource!.Text = metrics;
        if (page == 0 || page == 7) Fill(figures, vm.Last ?? vm.History.FirstOrDefault());
        if (taskInfo != null && vm.Last is { } s)
        {
            if (quality != null)
            {
                quality.Foreground = s.PendingCount > 0 || s.State is "STALLED" or "PARTIALLY_COMPLETED" ?
                    Ink(dark ? "#F9C979" : "#954612") : Text;
                quality.Text =
                    $"{L("Saved messages", "সংরক্ষিত বার্তা")} {s.Total:N0}    •    {L("Pending IDs", "আইডি যাচাই বাকি")} {s.PendingCount}    •    {L("Unknown sender", "অজানা প্রেরক")} {s.Unknown}    •    {StateLabel(s.State)}\n" +
                    $"{L("Voice notes", "ভয়েস নোট")} {s.Voices}    •    {L("Calls", "কল")} {s.Calls}    •    {L("Shared messages", "শেয়ার করা বার্তা")} {s.Shares}    •    {L("Photo items", "ছবির সংখ্যা")} {s.Photos}\n" +
                    $"{L("Late IDs recovered", "ফিরে পাওয়া")} {s.Recovered}    •    {L("Type corrections", "ধরন সংশোধন")} {s.Corrections}    •    {L("Gap checks", "ফাঁক যাচাই")} {s.Gaps}    •    {L("Restarts", "পুনরায় খোঁজা")} {s.Restarts}\n" +
                    $"{L("Saved batches", "সংরক্ষিত ব্যাচ")} {s.Batches}    •    {L("Repeated IDs", "পুনরাবৃত্তি")} {s.SeenAgain+s.Duplicates}    •    {L("Text log entries","লেখার লগ")} {s.Logged}" +
                    (s.PendingCount>0 ? L("\nA message disappeared. Keep this scan and resume in the original conversation.","\nএকটি বার্তা এখন দেখা যাচ্ছে না। এই ফল রাখুন, একই চ্যাটে আবার চালান।") : "");
            }
            taskInfo.Old.Text = Date(s.Oldest); taskInfo.Time.Text = TimeSpan.FromSeconds(s.Seconds).ToString("c");
            taskInfo.Rate.Text = vm.Running ? $"+{vm.LastMinute:N0}" : "—";
            taskInfo.Last.Text = s.LastProgress == 0 ? "—" : DateTimeOffset.FromUnixTimeSeconds(s.LastProgress).ToLocalTime().ToString("T");
        }
    }
    static string Date(long? stamp) => stamp.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds(stamp.Value).ToLocalTime().ToString("g") : "—";
}
