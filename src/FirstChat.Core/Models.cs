using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace FirstChat;

public enum Stage { CREATED, INITIALIZING, WAITING_FOR_LOGIN, WAITING_FOR_CONVERSATION, RUNNING, LOADING_HISTORY, PROCESSING_MESSAGES, WAITING_FOR_NETWORK, PAUSED, RECOVERING, STALLED, COMPLETED, PARTIALLY_COMPLETED, CANCELLED, FAILED }
public sealed record Item(string? Id, string? Sender, bool Mine, long? Time, string Kind, string? Text = null, string? Media = null, int Seconds = 0, int PhotoCount = 0)
{
    public static readonly string[] Kinds = ["text", "emoji", "photo", "video", "audio", "voice", "sticker", "gif", "file", "link", "post", "reel", "reply", "forwarded", "edited", "attachment", "unknown", "audio-call", "video-call", "missed-call", "reaction", "system", "unsent", "deleted"];
    public bool Event => Array.IndexOf(Kinds, Kind) >= 17;
    public int Role => Mine ? 1 : string.IsNullOrWhiteSpace(Sender) ? 0 : 2;
    public bool Stable => !string.IsNullOrWhiteSpace(Id);
    public string Key => Stable ? "I" + Token.Hash(Id!) : "F" + Token.Hash(System.Text.Json.JsonSerializer.Serialize(new { Sender, Mine, Time, Kind, Text, Media }));
    public void Validate()
    {
        if (!Kinds.Contains(Kind) || Id?.Length > 1024 || Sender?.Length > 200 || Text?.Length > 200000 || Media?.Length > 8192 || Time is < 0 or > 253402300799999 || PhotoCount is < 0 or > 10000 || Seconds < 0) throw new InvalidDataException("Invalid message");
    }
}
public static class Token
{
    public static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)))[..32];
    public static bool Allowed(string? address) => Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == "https" && uri.IsDefaultPort && uri.UserInfo == "" && uri.Host is "facebook.com" or "www.facebook.com" or "m.facebook.com" or "messenger.com" or "www.messenger.com" or "accountscenter.facebook.com";
    public static string? Thread(string? address)
    {
        if (!Allowed(address)) return null;
        var uri = new Uri(address!);
        if (!Regex.IsMatch(uri.AbsolutePath, uri.Host.EndsWith("messenger.com") ? @"^/(?:e2ee/)?t/[\w.-]+/?$" : @"^/messages/(?:e2ee/)?t/[\w.-]+/?$")) return null;
        return uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
    }
}
public sealed record RenderGap(string? Left, string? Id, string? Right, string? Replacement = null)
{
    // Clipped neighbours may be outside either saved endpoint. Preserve
    // the tuple without asserting membership until the endpoint returns.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool Unplaced { get; init; }

    public RenderGap AsKeys()
    {
        static string? Key(string? id) => id switch
        {
            null => null,
            { Length: > 0 and <= 1024 } => "I" + Token.Hash(id),
            _ => throw new CoverageException("Invalid gap")
        };
        return new(Key(Left), Key(Id), Key(Right), Key(Replacement)) { Unplaced = Unplaced };
    }

    public int Locate(string[] keys)
    {
        int left = Left == null ? -1 : Array.IndexOf(keys, Left);
        int right = Right == null ? keys.Length : Array.IndexOf(keys, Right);
        if (Left != null && left < 0 || right < 0) return -1;
        if (Replacement != null)
        {
            int other = Array.IndexOf(keys, Replacement);
            if (other<=left || other>=right) return -1;
        }
        // An anonymous gap needs both neighbours and at least one real row.
        // The counter must confirm the entire intervening sequence.
        int at = Id != null ? Array.IndexOf(keys, Id)
            : Left != null && Right != null && right >= left + 2 ? left + 1 : -1;
        return at > left && at < right ? at : -1;
    }
}
public record Frame(string Route, Item[] Rows, bool Bottom, bool Top, bool Evidence, bool Busy, bool Reverse, double Position = 0, double Height = 0, bool CallActive = false, string[][]? Transient = null, bool Lost = false, RenderGap[]? Gaps = null, bool GapOnly = false)
{
    public HistoryBlock Block { get; init; }
    internal Frame ExcludeLaterGaps(string? cutoff, Func<string,bool> protectedId)
    {
        if(cutoff==null || Gaps is not {Length:>0}) return this;
        int tip=Array.FindIndex(Rows,x=>x.Stable && x.Key==cutoff);
        if(Gaps.Length>256) throw new CoverageException("Too many loading slots");
        RenderGap? hidden=null;
        if(tip<0)
        {
            // A keyed slot can itself be the saved cutoff. The first mounted
            // row on its right bounds all later gaps even if the next slot is
            // also hidden. Keep the cutoff mandatory independently of arrivals.
            var matches=Gaps.Where(g=>g.Id!=null && g.AsKeys().Id==cutoff).ToArray();
            if(matches.Length!=1 || matches[0].Right==null) return this;
            hidden=matches[0];
            var cursor=hidden;
            for(int i=0;cursor.Right!=null;i++)
            {
                if(i>=Gaps.Length) throw new CoverageException("Cyclic loading slots");
                int right=Array.FindIndex(Rows,x=>x.Id==cursor.Right);
                if(right>=0)
                {
                    if(hidden.Left!=null && Array.FindIndex(Rows,x=>x.Id==hidden.Left)>=right) return this;
                    tip=right-1;
                    break;
                }
                var next=Gaps.Where(s=>s.Id==cursor.Right && s.Left==cursor.Id).ToArray();
                if(next.Length!=1) return this;
                cursor=next[0];
                if(cursor.Right==null) tip=Rows.Length-1;
            }
        }
        // Only follow reciprocal links from a visible cutoff or a later row.
        // An unmounted neighbour is not by itself proof of a later arrival.
        var after=Rows.Skip(hidden==null?tip:tip+1).Where(r=>r.Stable).Select(r=>r.Id!).ToHashSet();
        if(hidden!=null) after.Add(hidden.Id!);
        var preceding=Rows.Take(tip+1).Where(r=>r.Stable).Select(r=>r.Id!).ToHashSet();
        var outside=new HashSet<RenderGap>();
        var dropped=new HashSet<string>();
        bool advanced;
        do
        {
            advanced=false;
            foreach(var gap in Gaps)
            {
                if(outside.Contains(gap) || gap.Left==null || !after.Contains(gap.Left)) continue;
                if(gap.Right!=null)
                {
                    int right=Array.FindIndex(Rows,x=>x.Id==gap.Right);
                    if(right>=0 && right<=Math.Max(tip,Array.FindIndex(Rows,x=>x.Id==gap.Left))) continue;
                    if(right<0 && !(gap.Id==null && gap.Left!=gap.Right && dropped.Contains(gap.Right)) &&
                        (gap.Id==null || !Gaps.Any(s=>s.Id==gap.Right && s.Left==gap.Id))) continue;
                }
                var keys=gap.AsKeys();
                if(keys.Id!=null && (preceding.Contains(gap.Id!) || protectedId(keys.Id)) ||
                    keys.Replacement!=null && (preceding.Contains(gap.Replacement!) || protectedId(keys.Replacement))) continue;
                outside.Add(gap);
                if(gap.Id!=null) advanced|=dropped.Add(gap.Id) | after.Add(gap.Id);
            }
        } while(advanced);
        var kept=Gaps.Where(gap=>!outside.Contains(gap))
            .Select(gap=>gap==hidden ? gap with {Right=null} : gap).ToArray();
        return this with { Gaps=kept, Busy=Busy && (kept.Length>0 || !GapOnly) };
    }
}
public record Checkpoint(string Id, string Thread, string Mode, string[] Latest, string[] Previous, long Total = 0, long Mine = 0, long Other = 0, long Unknown = 0, long Duplicates = 0, bool Ambiguous = false, long Seconds = 0, string State = "CREATED", long Updated = 0, string? Cursor = null, long? Oldest = null, long? Newest = null, long LastProgress = 0, long Recovered = 0, long Gaps = 0, long Batches = 0, string[][]? Anchors = null, long SeenAgain = 0, string? ParticipantScope = null, long Voices = 0, long Calls = 0, long Shares = 0, long Revision = 0, string[]? Pending = null, string? PendingProof = null, int PendingCount = 0, int Protocol = 0, long Corrections = 0, long Restarts = 0, long Logged = 0, long Photos = 0, RenderGap[]? Rendering = null, bool UpdatedOnly = false, string? StartTip = null, long PhotoMessages = 0, long Links = 0, long Reels = 0, string[]? Review = null)
{
    // Optional for older checkpoints. No identifiers, text, sender labels or timestamps.
    public ReviewSummary? LastReview { get; init; }
    public HistoryStats? History { get; init; }
    public int OrderWindows { get; init; }
    // Before the first batch the prefix is the whole ordered window.
    // Partial windows preserve ordering until the combined order is unique.
    public string[]? StartupPrefix { get; init; }
    public string[]? StartupExtra { get; init; }
    public string[][]? StartupWindows { get; init; }
    public bool StartupConflict { get; init; }
    public int StartupMissing { get; init; }
    public string[]? PendingKinds { get; init; }
    public int[]? PendingPhotos { get; init; }
    public static Checkpoint New(string thread, string mode = "Count") => new(Guid.NewGuid().ToString("N"), thread, mode, [], [], Protocol: 5);
    public int Awaiting => PendingCount + (StartTip!=null ?
        Math.Max(StartupConflict ? 1 : 0,Math.Max(StartupMissing,StartupExtra?.Length ?? 0)) : StartupPrefix?.Length ?? 0) +
        (Rendering?.Length ?? 0) + (Review == null ? 0 : Math.Max(1,Review.Length));
    public bool Balanced => Total == Mine + Other + Unknown;
}
public enum ReviewStop { Interrupted, Missing, Order, Sender, Conflict, Unconfirmed, Disappeared, Loading, Overlap }
public sealed record ReviewSummary(int Matched, int Expected, int Extra, ReviewStop Reason)
{
    // Only a traversal that reached both endpoints may report missing records.
    public int? Missing => Reason==ReviewStop.Missing ? Expected-Matched : null;
}
public record Alignment(int Shared, int Take, bool Gap, bool Uncertain);
public static class MessageIdentityEngine
{
    public static bool Share(string kind) => kind is "photo" or "link" or "post" or "reel";
    public static bool Promotion(string from, string to) =>
        from != to && (from is "text" or "unknown" or "attachment" or "audio" or "reply" or "forwarded" or "edited" or "emoji" &&
            (Share(to) || to is "voice" or "video" or "file" or "sticker" or "gif")
            || from == "link" && to is "post" or "reel" || from=="video" && to=="reel");

    // Adjacent player/preview copies describe one message. A non-adjacent
    // repeat has no trustworthy position and cannot serve as an anchor.
    public static Item[] MergeWindow(Item[] rows)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<Item>(rows.Length);
        for (int i=0;i<rows.Length;)
        {
            var item=rows[i];
            if(!item.Stable || !seen.Add(item.Id!)) throw new CoverageException("Ambiguous message order");
            int start=i++;
            while(i<rows.Length && rows[i].Id==item.Id) i++;
            result.Add(i==start+1 ? item : Merge(rows[start..i]));
        }
        return result.ToArray();
    }

    // Only a richer, compatible representation wins. A call cannot silently
    // replace a message and unrelated kinds have no order-dependent winner.
    public static Item Merge(IEnumerable<Item> group)
    {
        var best = group.First();
        foreach (var row in group.Skip(1))
        {
            if (row.Role != best.Role || row.Event != best.Event || row.Role == 2 && row.Sender != best.Sender)
                throw new CoverageException("Conflicting sender or event");
            var other = row;
            if (row.Kind == best.Kind ? row.PhotoCount>best.PhotoCount : Promotion(best.Kind,row.Kind))
                (best,other)=(row,best);
            else if (row.Kind!=best.Kind && !Promotion(row.Kind, best.Kind))
                throw new CoverageException("Conflicting message types");
            best=best with { Time=best.Time??other.Time, Text=string.IsNullOrWhiteSpace(best.Text)?other.Text:best.Text };
        }
        return best;
    }

    public static int[]? Insertions(string[] saved, string[] current)
    {
        if (saved.Length < 2 || current.Length <= saved.Length || saved[0] != current[0] || saved[^1] != current[^1]) return null;
        int next = 0;
        var added = new List<int>();
        for (int i = 0; i < current.Length; i++)
        {
            if (next < saved.Length && current[i] == saved[next]) next++;
            else added.Add(i);
        }
        return next == saved.Length ? added.ToArray() : null;
    }
    // DOM order is oldest first. Older windows end with the previous window's prefix.
    public static Alignment Align(string[] before, string[] current)
    {
        if (current.Length == 0) return new(0, 0, true, true);
        if (before.Length == 0) return new(0, current.Length, false, current.Any(x => x.StartsWith('F')));
        // Interior matches can hide a gap. Require the verified oldest edge.
        int at = Array.IndexOf(current, before[0]);
        if (at < 0) return new(0, 0, true, true);
        int shared = Math.Min(current.Length - at, before.Length);
        if (shared < Math.Min(2, before.Length) ||
            !current.AsSpan(at, shared).SequenceEqual(before.AsSpan(0, shared)) ||
            current.Take(at).Intersect(before).Any())
            return new(0, 0, true, true);
        return new(shared, at, false, current.Any(x => x.StartsWith('F')));
    }
}
public interface IPositionHint
{
    Task<bool> Restore(string route, double position, double height, CancellationToken ct);
}
public interface IConversationAdapter
{
    Task<Frame> ObserveAsync(string thread, CancellationToken ct);
    Task MoveAsync(string thread, string action, CancellationToken ct);
}
public sealed class CoverageException(string reason) : Exception(reason);
public sealed class ScanControl
{
    public Func<int, CancellationToken, Task> Delay { get; init; } = Task.Delay;
    public Func<int, CancellationToken, Task>? Settle;
    int cleanReads;
    public bool CanPollEarly => cleanReads >= 3 && !Paused;
    public void ObserveClean(bool clean) => cleanReads = clean ? Math.Min(cleanReads + 1, 3) : 0;
    public volatile bool Paused;
    public volatile bool PauseAcknowledged;
    internal long PausedMilliseconds { get; private set; }
    internal int PauseSequence { get; private set; }
    public volatile int Interval = 550;
    public async Task Wait(int ms, CancellationToken ct)
    {
        if (ms > 0 || Paused) ObserveClean(false);
        await Delay(ms, ct);
        if (Paused)
        {
            PauseAcknowledged = true;
            long started=Environment.TickCount64;
            PauseSequence++;
            try { while (Paused) await Task.Delay(100, ct); }
            finally { PausedMilliseconds+=Environment.TickCount64-started; PauseAcknowledged = false; }
        }
        ct.ThrowIfCancellationRequested();
    }
}
