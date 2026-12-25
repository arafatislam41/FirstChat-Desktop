namespace FirstChat;

public static class Diagnostics
{
    public static string Fixture(int count, int offset = 0) => """
 <!doctype html><meta charset="utf-8"><style>body{font:16px Segoe UI}section{height:550px;width:680px;overflow:auto}section>div{height:48px}</style>
 <main><section role="log"><header><img alt="Demo"><h3>Conversation began</h3></header></section></main><script>
 """ + $"let count={count},offset={offset};" + """
 const log=document.querySelector('section')
 for(let i=0;i<count;i++){
 const n=i+offset,el=document.createElement('div')
 el.dataset.messageId='m'+n;el.setAttribute('aria-label','Enter, Message sent January 1, 2025, 10:00 AM by '+(n%2?'Example':'You')+': Hello')
 el.textContent='Hello';log.append(el)
 }
 </script>
 """;
    public static async Task Run(string dir, bool soak, int minutes = 120)
    {
        Directory.CreateDirectory(dir);
        string output = Path.Combine(dir, "results.txt");
        void Log(string value) => File.AppendAllText(output, DateTime.UtcNow.ToString("O") + " " + value + Environment.NewLine);
        using var host = new Browser(true);
        var window = new Window { Title = "FirstChat · Local synthetic verification", Content = host.View, Width = 860, Height = 700, ShowActivated = false, ShowInTaskbar = false, WindowState = WindowState.Minimized };
        window.Show();
        try
        {
            await host.Init(Path.Combine(dir, "Profile"));
            Log("Runtime " + host.View.CoreWebView2.Environment.BrowserVersionString);
            await host.FixturePage(Fixture(100));
            const string topic = Browser.Fixture;
            await host.MoveAsync(topic, "latest", default);
            var frame = await host.ObserveAsync(topic, default);
            Log($"Mounted {frame.Rows.Length} • bottom {frame.Bottom} • self {frame.Rows.Count(x => x.Mine)}");
            if (frame.Rows.Length != 100 || !frame.Bottom || frame.Rows.Count(x => x.Mine) != 50) throw new InvalidDataException();
            await host.MoveAsync(topic, "older", default);
            if ((await host.ObserveAsync(topic, default)).Bottom) throw new InvalidDataException();
            window.Hide();
            using var store = new Store(Path.Combine(dir, "validation.db"));
            var cp = Checkpoint.New(topic); var timer = Stopwatch.StartNew(); int i = 0;
            var proc = Process.GetCurrentProcess();
            long peak = 0; int browserPid = (int)host.View.CoreWebView2.BrowserProcessId;
            using var edge = Process.GetProcessById(browserPid);
            (long Memory, long Cpu, int Count) BrowserUsage()
            {
                long bytes = 0, cpu = 0;
                int count = 0;
                foreach (var info in host.View.CoreWebView2.Environment.GetProcessInfos())
                {
                    try
                    {
                        using var child = Process.GetProcessById(info.ProcessId);
                        bytes += child.WorkingSet64;
                        cpu += (long)child.TotalProcessorTime.TotalMilliseconds;
                        count++;
                    }
                    catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }
                }
                return (bytes,cpu,count);
            }
            do
            {
                if (i > 0) await host.View.ExecuteScriptAsync("Array.from(log.querySelectorAll('div')).forEach((n,j)=>n.dataset.messageId='m'+(" + i + "*80+j))");
                var batch = (await host.ObserveAsync(topic, default)).Rows;
                var keys = batch.Select(x => x.Key).ToArray();
                cp = await Task.Run(() => store.Commit(cp, batch, keys));
                if (cp.Total != 100 + i * 80 || cp.Mine * 2 != cp.Total) throw new InvalidDataException("Mismatch");
                i++;
                proc.Refresh(); edge.Refresh(); peak = Math.Max(peak, proc.WorkingSet64);
                if (i % 30 == 1 || !soak)
                {
                    var usage = BrowserUsage();
                    Log($"childrenAndBrowserRam={usage.Memory} browserCpuMs={usage.Cpu} processes={usage.Count} tick={i} rows={cp.Total} dup={cp.Duplicates} cpu_ms={proc.TotalProcessorTime.TotalMilliseconds:F0} ram={proc.WorkingSet64} browserParentRam={edge.WorkingSet64} db={new FileInfo(Path.Combine(dir, "validation.db")).Length}");
                }
                if (soak) await Task.Delay(2000);
            } while (soak ? timer.Elapsed.TotalMinutes < minutes : i < 3);
            if (!store.MatchesTotals(cp) || cp.Duplicates != (i - 1) * 20L || store.Messages(cp.Id).Length != 0)
                throw new InvalidDataException("Final totals or privacy mismatch");
            Log($"PASS hidden WebView2 elapsed={timer.Elapsed.TotalSeconds:F1} expected={100 + (i - 1) * 80} actual={cp.Total} peakWorking={proc.PeakWorkingSet64}");
        }
        catch (Exception e) { Log("FAIL " + e.GetType().Name + " " + e.HResult + " " + e.StackTrace?.Split('\n').FirstOrDefault()); Environment.ExitCode = 1; }
        finally { window.Close(); }
    }
}
