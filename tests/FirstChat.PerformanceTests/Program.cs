using FirstChat;
using System.Diagnostics;
using System.Text.Json;
var n = int.Parse(args[0]);
var dir = Directory.CreateTempSubdirectory("fcbench-");
try
{
    using var proc = Process.GetCurrentProcess();
    var cpu = proc.TotalProcessorTime;
    var watch = Stopwatch.StartNew();
    long missing = 0, wrong = 0, records = 0; long peak = 0; int injected = 0;
    var file = Path.Combine(dir.FullName, "bench.db");
    using var store = new Store(file);
    var cp = Checkpoint.New("benchmark");
    for (int start = 0; start < n; start += 2000)
    {
        var batch = new List<Item>();
        for (int i = start; i < Math.Min(n, start + 2000); i++)
        {
            var msg = new Item(i.ToString(), i % 2 == 0 ? "You" : "Other", i % 2 == 0, 1600000000000 + i * 60000L, "text", "Hi");
            batch.Add(msg);
            if (i % 100 == 0) { batch.Add(msg); injected++; }
        }
        cp = store.Commit(cp, batch, []); proc.Refresh(); peak = Math.Max(peak, proc.WorkingSet64);
    }
    foreach (var row in store.Records(cp.Id))
    {
        var idx = (row.Time!.Value - 1600000000000) / 60000;
        if (idx != records) missing++;
        if (row.Role != (idx % 2 == 0 ? 1 : 2)) wrong++;
        records++;
    }
    var analytics = Analytics.Compute(store, cp, false);
    if (analytics.Dated != n || cp.Total != n || records != n || wrong != 0 || missing != 0 || cp.Duplicates != injected) throw new Exception("Count mismatch");
    proc.Refresh();
    Console.WriteLine(JsonSerializer.Serialize(new { expected = n, actual = records, missing, wrong, duplicates = cp.Duplicates, elapsedMs = watch.ElapsedMilliseconds, cpuMs = (long)(proc.TotalProcessorTime - cpu).TotalMilliseconds, peakWorkingSet = proc.PeakWorkingSet64, dbBytes = dir.EnumerateFiles().Sum(x => x.Length) }));
}
finally { dir.Delete(true); }
