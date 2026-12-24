using Microsoft.Extensions.DependencyInjection;
namespace FirstChat;

public sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Test profiles are isolated. Normal launches share a single user data folder.
        bool isolated = args.Length == 2 && args[0] is "--self-test" or "--probe" or "--soak" or "--overnight";
        using var instance = new Mutex(false, @"Local\FirstChatDesktop-" + Token.Hash(Paths.Root));
        if (!isolated)
        {
            try { if (!instance.WaitOne(0)) { MessageBox.Show("FirstChat Desktop is already open. Check the system tray."); return 0; } }
            catch (AbandonedMutexException) { /* The previous process exited during a scan. */ }
        }
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            if (args.Length == 2 && args[0] is "--soak" or "--probe" or "--overnight")
            {
                await Diagnostics.Run(Path.GetFullPath(args[1]), args[0] != "--probe", args[0] == "--overnight" ? 480 : 120); app.Shutdown(Environment.ExitCode); return;
            }
            if (args.Length == 2 && args[0] == "--self-test")
            {
                Paths.Root = Path.Combine(Path.GetFullPath(args[1]), "isolated-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Paths.Root);
                await Acceptance.Run(Path.GetFullPath(args[1])); app.Shutdown(Environment.ExitCode); return;
            }
            Directory.CreateDirectory(Paths.Root);
#if FIELDTEST
 if(args.Contains("--field")){
 await FieldTest.Run(args);app.Shutdown();return;
 }
#endif
            if (args.Contains("--signin"))
            {
                var window = new MessengerWindow(Paths.Root) { CanExit = true };
                window.Changed += value => Paths.Log(value == "Browser ready" ? "browser_ready" : value == "Conversation" ? "thread_open" : "browser_status");
                window.Picked += key => { using var db = new Store(Paths.Db); db.Setting("selected", key); window.Signal("Selected. Close this window to return."); };
                window.Closed += (_, _) => app.Shutdown();
                window.Show(); await window.Start(); return;
            }
            try
            {
                var services = new ServiceCollection().AddSingleton<Coordinator>().AddSingleton<Shell>().BuildServiceProvider();
                var shell = services.GetRequiredService<Shell>(); app.MainWindow = shell; shell.Show();
            }
            catch (Exception ex) { Paths.Log("startup_" + ex.GetType().Name); MessageBox.Show("FirstChat could not open. Check the local data folder.", "FirstChat"); app.Shutdown(1); }
        };
        try { return app.Run(); }
        finally { if (!isolated) instance.ReleaseMutex(); }
    }
}
