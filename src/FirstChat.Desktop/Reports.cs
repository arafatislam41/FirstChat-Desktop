using ClosedXML.Excel;
using System.Text;
using System.Net;
namespace FirstChat;

public static class ReportFile
{
    public static IEnumerable<(string Section, string Item, string Value)> Rows(Analytics a)
    {
        var s = a.Summary;
        yield return ("FirstChat Desktop", a.Version, a.GeneratedUtc.ToString("u"));
        yield return ("Coverage", s.State, a.Coverage);
        yield return ("Summary", "Total", s.Total.ToString());
        yield return ("Summary", "Sent", s.Mine.ToString());
        yield return ("Summary", "Received", s.Other.ToString());
        yield return ("Summary", "Unknown", s.Unknown.ToString());
        yield return ("Summary", "Elapsed seconds", s.Seconds.ToString());
        yield return ("Summary", "Records with dates", a.Dated.ToString());
        yield return ("Summary", "Call seconds", a.CallSeconds.ToString());
        yield return ("Summary", "Repeated IDs", (s.Duplicates + s.SeenAgain).ToString());
        yield return ("Coverage", "Late rows recovered", s.Recovered.ToString());
        yield return ("Coverage", "Gap retries", s.Gaps.ToString());
        yield return ("Coverage", "Saved batches", s.Batches.ToString());
        yield return ("Coverage", "Pending confirmation", s.PendingCount.ToString());
        yield return ("Coverage", "Recovery restarts", s.Restarts.ToString());
        yield return ("Coverage", "Media corrections", s.Corrections.ToString());
        yield return ("Coverage", "Verification", s.Protocol < 4 ? "Legacy" : $"Protocol {s.Protocol}");
        yield return ("Coverage", "Source", s.Mode);
        yield return ("Coverage", "Newer messages only on last update", s.UpdatedOnly.ToString());
        yield return ("Coverage", "Earliest observed time (UTC)", s.Oldest is long t ? DateTimeOffset.FromUnixTimeMilliseconds(t).ToString("u") : "Unknown");
        yield return ("Summary", "Shared messages", s.Shares.ToString());
        yield return ("Summary", "Observed photo items", s.Protocol < 4 ? "Unknown" : s.Photos.ToString());
        yield return ("Summary", "Voice notes", s.Voices.ToString());
        yield return ("Summary", "Call events", s.Calls.ToString());
        yield return ("Summary", "Active days", a.Days.Count.ToString());
        yield return ("Summary", "First dated UTC", s.Oldest.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds(s.Oldest.Value).ToString("u") : "—");
        yield return ("Summary", "Latest dated UTC", s.Newest.HasValue ? DateTimeOffset.FromUnixTimeMilliseconds(s.Newest.Value).ToString("u") : "—");
        yield return ("Summary", "Longest streak", a.LongestStreak.ToString());
        yield return ("Summary", "Longest gap hours", a.LongestGapHours?.ToString() ?? "—");
        yield return ("Summary", "Response minutes (observed)", a.ResponseMinutes?.ToString() ?? "—");
        foreach (var (group, map) in new[] { ("Participants", a.People), ("Types", a.Types), ("Events", a.Events), ("Monthly", a.Months), ("Yearly", a.Years), ("Hour UTC", a.Hours), ("Daily UTC", a.Days), ("Week", a.Weeks), ("After 8h break", a.Starts) })
            foreach (var (k, v) in map) yield return (group, k, v.ToString());
    }
    static string Quote(string s)
    {
        if (s.TrimStart().FirstOrDefault() is '=' or '+' or '-' or '@') s = "'" + s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }
    public static string Html(Analytics a)
    {
        var b = new StringBuilder("""
 <!doctype html><html><meta charset="utf-8"><meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
 <title>FirstChat Desktop</title><style>body{font:14px 'Segoe UI';max-width:890px;margin:32px auto;color:#14314a}h1{color:#076d70}
 section{break-inside:avoid;margin:22px 0}td,th{border-bottom:1px solid #d5e2ec;padding:7px;text-align:left;overflow-wrap:anywhere}table{table-layout:fixed;width:100%;border-collapse:collapse}td:first-child{width:24%;color:#176269}tr{break-inside:avoid}meter{width:55%;height:18px;margin:0 15px}</style>
 <h1>FirstChat Desktop</h1><p>Local conversation summary · v1.0.1-beta.1</p>
 """);
        string E(string s) => WebUtility.HtmlEncode(s);
        foreach (var (name, dict) in new[] { ("Participants", a.People), ("Message types", a.Types), ("Monthly activity · UTC", a.Months) })
        {
            if (dict.Count == 0) continue;
            b.Append($"<section><h2>{name}</h2>");
            var max = dict.Values.Max();
            foreach (var (k, v) in dict.OrderByDescending(x => x.Value).Take(12)) b.Append($"<p>{E(k)} <meter min='0' max='{max}' value='{v}'></meter> {v:N0}</p>");
            b.Append("</section>");
        }
        b.Append("<table><thead><tr><th>Section</th><th>Metric</th><th>Value</th></tr></thead>");
        foreach (var (g, k, v) in Rows(a)) b.Append($"<tr><td>{E(g)}</td><td>{E(k)}</td><td>{E(v)}</td></tr>");
        return b.Append("</table><p>Metrics describe observed records only. Response times use dated speaker changes within eight hours.</p></html>").ToString();
    }
    public static async Task Write(string file, Analytics a)
    {
        var ext = Path.GetExtension(file).ToLowerInvariant();
        if (ext == ".pdf")
        {
            var w = new Window { Width = 950, Height = 650, ShowInTaskbar = false, ShowActivated = false, WindowState = WindowState.Minimized };
            using var host = new Browser(true); w.Content = host.View; w.Show();
            try
            {
                await host.Init(Path.Combine(Paths.Root, "Print"));
                host.View.CoreWebView2.Settings.IsScriptEnabled = false;
                await host.FixturePage(Html(a));
                if (!await host.View.CoreWebView2.PrintToPdfAsync(file)) throw new IOException("PDF");
            }
            finally { w.Close(); }
            return;
        }
        await Task.Run(() =>
        {
            switch (ext)
            {
                case ".html": File.WriteAllText(file, Html(a)); break;
                case ".json": File.WriteAllText(file, JsonSerializer.Serialize(a, new JsonSerializerOptions { WriteIndented = true })); break;
                case ".csv": File.WriteAllLines(file, Rows(a).Select(x => string.Join(",", Quote(x.Section), Quote(x.Item), Quote(x.Value))).Prepend("section,item,value"), new UTF8Encoding(true)); break;
                case ".xlsx":
                    using (var book = new XLWorkbook())
                    {
                        var sheet = book.AddWorksheet("FirstChat");
                        int i = 1;
                        foreach (var (g, k, v) in Rows(a).Prepend(("Section", "Metric", "Value")))
                        {
                            sheet.Cell(i, 1).Value = g; sheet.Cell(i, 2).Value = k;
                            if (long.TryParse(v, out var number)) sheet.Cell(i, 3).Value = number; else sheet.Cell(i, 3).Value = v;
                            i++;
                        }
                        sheet.Row(1).Style.Font.Bold = true; sheet.Row(1).Style.Fill.BackgroundColor = XLColor.LightCyan;
                        sheet.Column(1).Width = 25; sheet.Column(2).Width = 40; sheet.Column(3).Width = 50; sheet.Column(3).Style.Alignment.WrapText = true;
                        sheet.SheetView.FreezeRows(1); book.SaveAs(file);
                    }
                    break;
                default: throw new InvalidDataException();
            }
        });
    }
}
