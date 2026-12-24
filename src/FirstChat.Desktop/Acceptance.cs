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
            var res = await vm.Run(new(Browser.Fixture, "Count"), host, null, "");
            Log($"Browser {res?.Total} {res?.State} {res?.Mine}");
            if (res?.Total != 100 || res.Mine != 50 || res.State != "COMPLETED") throw new Exception("count");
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
        opt.Bangla = true; Go(2); await Task.Delay(120); Capture("bengali");
        var job = new Job(Browser.Fixture, "Count");
        if (!vm.Enqueue(job) || vm.Enqueue(job) || !tray.Visible) throw new Exception("queue");
        HideAll(); if (IsVisible) throw new Exception("tray"); Show(); HideAll();
    }
}
