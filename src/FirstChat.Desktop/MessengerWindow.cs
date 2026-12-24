namespace FirstChat;

public sealed class MessengerWindow : Window
{
    public Browser Host { get; private set; } = null!;
    readonly DockPanel surface = new();
    readonly TextBlock status = new() { Text = "Starting WebView2", Margin = new(10), TextWrapping = TextWrapping.Wrap };
    readonly string profile;
    public string? Selected;
    bool busy;
    public bool Busy { get => busy; set { busy = value; if (Host != null) Host.View.Active = value; } }
    public event Action<string>? Changed;
    public event Action<string>? Picked;
    public bool CanExit;
    public MessengerWindow(string folder, bool bn = false)
    {
        profile = Path.Combine(folder, "Browser");
        Title = "FirstChat Desktop   /   Messenger"; Width = 1160; Height = 750; MinWidth = 620; MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; Background = Brushes.White; FontFamily = new("Segoe UI"); FontSize = 14;
        Content = surface;
        var top = new WrapPanel { Margin = new(10) };
        DockPanel.SetDock(top, Dock.Top); surface.Children.Add(top);
        void Add(string text, Action action)
        {
            var b = new Button { Content = text, Margin = new(3), Padding = new(13, 6, 13, 6), Background = Brushes.White, BorderBrush = Brushes.LightSlateGray };
            b.Click += (_, _) => { try { action(); } catch { Signal("Browser unavailable"); } }; top.Children.Add(b);
        }
        Add("←", () => { if (!Busy && Host.View.CanGoBack) Host.View.GoBack(); });
        Add("→", () => { if (!Busy && Host.View.CanGoForward) Host.View.GoForward(); });
        Add(bn ? "রিফ্রেশ" : "Reload", () => { if (!Busy) Host.View.Reload(); });
        Add("Facebook", () => { if (!Busy) Host.View.CoreWebView2.Navigate("https://www.facebook.com/messages/"); });
        Add("Messenger", () => { if (!Busy) Host.View.CoreWebView2.Navigate("https://www.messenger.com/"); });
        Add(bn ? "বাইরের ব্রাউজার" : "Open externally", () => Process.Start(new ProcessStartInfo("https://www.facebook.com/messages/") { UseShellExecute = true }));
        Add(bn ? "এই চ্যাট বাছুন" : "Select conversation", async () =>
        {
            if (Busy || Host.Current is not string key) { Signal("Open a conversation first"); return; }
            try
            {
                await Host.MoveAsync(key, "check", default);
                if (Host.Current != key) return;
                Selected = key; Signal("Conversation selected"); Picked?.Invoke(key);
            }
            catch { Signal("No supported transcript yet. Wait for loading or use a local export."); }
        });
        Add(bn ? "ড্যাশবোর্ড" : "Dashboard", () => { if (Owner != null) { Owner.Show(); Owner.WindowState = WindowState.Normal; Owner.Activate(); } Hide(); });
        top.Children.Add(status);
        var note = new TextBlock { Text = bn ? "পড়েননি এমন চ্যাট খুললে পঠিত দেখাতে পারে। লগইন, PIN ও OTP শুধু Facebook-এর পাতায় দিন।" : "Opening unread threads may send read receipts. Enter login, PIN or 2FA only on the Facebook page. Use the account menu to log out.", TextWrapping = TextWrapping.Wrap, Margin = new(14, 6, 14, 10), Foreground = Brushes.DarkSlateGray };
        DockPanel.SetDock(note, Dock.Top); surface.Children.Add(note);
        Closing += (_, e) => { if (!CanExit) { e.Cancel = true; Hide(); } };
        Closed += (_, _) => Host?.Dispose();
    }
    public void Signal(string text) { status.Text = text; Changed?.Invoke(text); }
    public async Task Start(bool navigate = true)
    {
        if (Host != null) { surface.Children.Remove(Host.View); Host.Dispose(); }
        Host = new Browser(); Host.View.Active = busy; Host.Status += Signal; surface.Children.Add(Host.View);
        try
        {
            await Host.Init(profile);
            if (navigate) Host.View.CoreWebView2.Navigate("https://www.facebook.com/messages/");
        }
        catch { Signal("WebView2 unavailable. Check installation."); }
    }
}
