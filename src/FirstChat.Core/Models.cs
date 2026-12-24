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
public record Frame(string Route, Item[] Rows, bool Bottom, bool Top, bool Evidence, bool Busy, bool Reverse, double Position = 0, double Height = 0, bool CallActive = false, string[][]? Transient = null, bool Lost = false);
public record Checkpoint(string Id, string Thread, string Mode, string[] Latest, string[] Previous, long Total = 0, long Mine = 0, long Other = 0, long Unknown = 0, long Duplicates = 0, bool Ambiguous = false, long Seconds = 0, string State = "CREATED", long Updated = 0, string? Cursor = null, long? Oldest = null, long? Newest = null, long LastProgress = 0, long Recovered = 0, long Gaps = 0, long Batches = 0, string[][]? Anchors = null, long SeenAgain = 0, string? ParticipantScope = null, long Voices = 0, long Calls = 0, long Shares = 0, long Revision = 0, string[]? Pending = null, string? PendingProof = null, int PendingCount = 0, int Protocol = 0, long Corrections = 0, long Restarts = 0, long Logged = 0, long Photos = 0)
{
    public static Checkpoint New(string thread, string mode = "Count") => new(Guid.NewGuid().ToString("N"), thread, mode, [], [], Protocol: 4);
    public bool Balanced => Total == Mine + Other + Unknown;
}
public record Alignment(int Shared, int Take, bool Gap, bool Uncertain);
public static class MessageIdentityEngine
{
    public static bool Share(string kind) => kind is "photo" or "link" or "post" or "reel";
    public static bool Promotion(string from, string to) =>
        from != to && (from is "text" or "unknown" or "attachment" or "audio" && (Share(to) || to is "voice" or "video" or "file" or "sticker" or "gif")
            || from == "link" && to is "post" or "reel");

    // Only a richer, compatible representation wins. A call cannot silently
    // replace a message and unrelated kinds have no order-dependent winner.
    public static Item Merge(IEnumerable<Item> group)
    {
        var best = group.First();
        foreach (var row in group.Skip(1))
        {
            if (row.Role != best.Role || row.Event != best.Event)
                throw new CoverageException("Conflicting sender or event");
            if (row.Kind == best.Kind)
            {
                if (row.PhotoCount > best.PhotoCount) best = row;
                continue;
            }
            if (Promotion(best.Kind, row.Kind)) best = row;
            else if (!Promotion(row.Kind, best.Kind)) throw new CoverageException("Conflicting message types");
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
    public volatile bool Paused;
    public volatile int Interval = 550;
    public async Task Wait(int ms, CancellationToken ct)
    {
        await Delay(ms, ct);
        while (Paused) await Task.Delay(200, ct);
        ct.ThrowIfCancellationRequested();
    }
}
