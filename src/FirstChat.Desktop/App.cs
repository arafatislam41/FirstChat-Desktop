using Microsoft.Extensions.DependencyInjection;
namespace FirstChat;

public sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args)
    {
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Startup += async (_, _) =>
        {
            if (args.Length == 2 && args[0] is "--soak" or "--probe")
            {
                await Diagnostics.Run(Path.GetFullPath(args[1]), args[0] == "--soak"); app.Shutdown(Environment.ExitCode); return;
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
        return app.Run();
    }
}
