using System.Globalization;
namespace FirstChat;

public sealed class Analytics
{
    public required Checkpoint Summary { get; init; }
    public string Version => "1.0.1-beta.1";
    public DateTime GeneratedUtc { get; } = DateTime.UtcNow;
    public string Coverage => Summary.PendingCount > 0 ? "Partial • unresolved IDs remain. Resume the original scan." :
        Summary.Protocol < 5 ? "Older verification rules. Recount to use the current checks." :
        Summary.State != "COMPLETED" ? "Partial • history not fully verified" :
        Summary.UpdatedOnly && Summary.Mode != "Hybrid" ? "Updated newer messages only. Older edits and deletions were not rechecked." :
        Summary.Mode == "Hybrid" ? "Selected export plus verified newer records. Earlier gaps and sender aliases may remain." : Summary.Mode == "Import" ? "Selected export only. Missing or unidentifiable records may affect totals." : Summary.State == "COMPLETED" && Summary.Unknown>0 ? "Accessible history only. Some senders are unknown." : Summary.State == "COMPLETED" ? "Accessible history only. Deleted, unsynced and older edited records may differ." : "Partial • history not fully verified";
    public SortedDictionary<string, long> People { get; } = new();
    public SortedDictionary<string, long> Days { get; } = new();
    public SortedDictionary<string, long> Months { get; } = new();
    public SortedDictionary<string, long> Years { get; } = new();
    public SortedDictionary<string, long> Hours { get; } = new();
    public SortedDictionary<string, long> Weeks { get; } = new();
    public SortedDictionary<string, long> Types { get; } = new();
    public SortedDictionary<string, long> Events { get; } = new();
    public SortedDictionary<string, long> Starts { get; } = new();
    public Dictionary<string, double> Contributions => People.ToDictionary(x => x.Key, x => Math.Round(100.0 * x.Value / Math.Max(1, Summary.Total), 2));
    public long CallSeconds { get; private set; }
    public long Dated { get; private set; }
    public int LongestStreak { get; private set; }
    public double? AverageActiveDay => Days.Count > 0 ? Math.Round((double)Dated / Days.Count, 2) : null;
    public double? DurationDays => Summary.Newest.HasValue ? Math.Round((Summary.Newest - Summary.Oldest ?? 0) / 86400000.0, 2) : null;
    public double? LongestGapHours { get; private set; }
    public double? ResponseMinutes { get; private set; }
    public string? PeakDay => Peak(Days);
    public string? PeakWeek => Peak(Weeks);
    public string? PeakHour => Peak(Hours);
    public string? PeakMonth => Peak(Months);
    static string? Peak(SortedDictionary<string, long> d) => d.Count > 0 ? d.MaxBy(x => x.Value).Key : null;
    static void Add(SortedDictionary<string, long> d, string k) => d[k] = d.GetValueOrDefault(k) + 1;
    public static Analytics Compute(Store store, Checkpoint s, bool showNames)
    {
        var a = new Analytics { Summary = s with { Thread = Token.Hash(s.Thread)[..8], Previous = [], Latest = [], PendingCount = s.Awaiting, Rendering = null, Review = null, StartTip = null, Pending = null, PendingProof = null, StartupPrefix = null, StartupExtra = null, StartupWindows = null, StartupConflict = false, StartupMissing = 0, PendingKinds = null, PendingPhotos = null, Anchors = null, ParticipantScope = null, Cursor = null } };
        DateTime? last = null; string? previous = null;
        var labels = new Dictionary<string, string>(); long replies = 0; double minutes = 0, gap = 0; int streak = 0, p = 0;
        foreach (var r in store.Records(s.Id))
        {
            if (r.Event) { Add(a.Events, r.Kind); a.CallSeconds += r.Seconds; continue; }
            if (!labels.TryGetValue(r.Who, out var who))
            {
                who = r.Role switch { 0 => "Unknown", 1 => "You", _ => "Person " + (++p) };
                if (showNames && r.Role == 2 && store.Name(s.Id, r.Who) is string name) who += " · " + name;
                labels[r.Who] = who;
            }
            Add(a.People, who); Add(a.Types, r.Kind);
            if (!r.Time.HasValue) continue;
            var t = DateTimeOffset.FromUnixTimeMilliseconds(r.Time.Value).UtcDateTime;
            if (t.Year < 2004 || t.Year > DateTime.UtcNow.Year + 1) continue;
            a.Dated++;
            var day = t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            Add(a.Days, day); Add(a.Months, day[..7]); Add(a.Years, day[..4]); Add(a.Hours, t.Hour.ToString("00"));
            Add(a.Weeks, $"{ISOWeek.GetYear(t)}-W{ISOWeek.GetWeekOfYear(t):00}");
            if (last?.Date != t.Date)
            {
                streak = last?.Date.AddDays(1) == t.Date ? streak + 1 : 1;
                a.LongestStreak = Math.Max(a.LongestStreak, streak);
            }
            if (last is DateTime prior)
            {
                var diff = (t - prior).TotalMinutes;
                gap = Math.Max(gap, diff);
                if (diff >= 480) Add(a.Starts, who);
                else if (diff > 0 && r.Role != 0 && previous != "Unknown" && previous != who) { minutes += diff; replies++; }
            }
            last = t; previous = who;
        }
        if (a.Dated >= 2) a.LongestGapHours = Math.Round(gap / 60, 2);
        if (replies > 0) a.ResponseMinutes = Math.Round(minutes / replies, 2);
        return a;
    }
}
