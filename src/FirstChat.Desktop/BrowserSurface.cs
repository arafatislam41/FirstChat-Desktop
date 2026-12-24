using System.Windows.Interop;
namespace FirstChat;

// Own the controller independently of WPF visibility. The top-level HWND can
// stay hidden in the tray while the authorized scan still requires layout.
public sealed class BrowserSurface : Border, IDisposable
{
    CoreWebView2Controller? controller;
    Window? owner;
    bool active;
    public CoreWebView2 CoreWebView2 => controller?.CoreWebView2!;
    public bool Active { get => active; set { active = value; Layout(); } }
    public Uri? Source => Uri.TryCreate(CoreWebView2?.Source, UriKind.Absolute, out var uri) ? uri : null;
    public bool CanGoBack => CoreWebView2?.CanGoBack == true;
    public bool CanGoForward => CoreWebView2?.CanGoForward == true;
    public void GoBack() => CoreWebView2.GoBack();
    public void GoForward() => CoreWebView2.GoForward();
    public void Reload() => CoreWebView2.Reload();
    public void NavigateToString(string html) => CoreWebView2.NavigateToString(html);
    public Task<string> ExecuteScriptAsync(string js) => CoreWebView2.ExecuteScriptAsync(js);
    public event EventHandler<CoreWebView2NavigationCompletedEventArgs> NavigationCompleted { add => CoreWebView2.NavigationCompleted += value; remove => CoreWebView2.NavigationCompleted -= value; }
    public async Task EnsureCoreWebView2Async(CoreWebView2Environment env)
    {
        owner = Window.GetWindow(this) ?? throw new InvalidOperationException();
        controller = await env.CreateCoreWebView2ControllerAsync(new WindowInteropHelper(owner).EnsureHandle());
        owner.LocationChanged += Moved; owner.StateChanged += Moved;
        LayoutUpdated += Moved; IsVisibleChanged += VisibilityChanged;
        Layout();
    }
    void VisibilityChanged(object sender, DependencyPropertyChangedEventArgs e) => Layout();
    void Moved(object? s, EventArgs e) { if (s == owner) controller?.NotifyParentWindowPositionChanged(); Layout(); }
    void Layout()
    {
        if (controller == null || owner == null) return;
        if (owner.WindowState != WindowState.Minimized && IsVisible && ActualHeight > 50)
        {
            var dp = VisualTreeHelper.GetDpi(this);
            var origin = TranslatePoint(new Point(), owner);
            var bounds = new System.Drawing.Rectangle((int)(origin.X * dp.DpiScaleX), (int)(origin.Y * dp.DpiScaleY), (int)(ActualWidth * dp.DpiScaleX), (int)(ActualHeight * dp.DpiScaleY));
            if (controller.Bounds != bounds) controller.Bounds = bounds;
        }
        else if (controller.Bounds.Height < 50) controller.Bounds = new(0, 0, 1200, 680);
        bool draw = Active || IsVisible && owner.WindowState != WindowState.Minimized;
        if (controller.IsVisible != draw) controller.IsVisible = draw;
    }
    public void Dispose()
    {
        if (owner != null) { owner.LocationChanged -= Moved; owner.StateChanged -= Moved; }
        LayoutUpdated -= Moved; IsVisibleChanged -= VisibilityChanged;
        controller?.Close(); controller = null;
    }
}
