using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
namespace FirstChat;

public enum Stage { CREATED, INITIALIZING, WAITING_FOR_LOGIN, WAITING_FOR_CONVERSATION, RUNNING, LOADING_HISTORY, PROCESSING_MESSAGES, WAITING_FOR_NETWORK, PAUSED, RECOVERING, STALLED, COMPLETED, PARTIALLY_COMPLETED, CANCELLED, FAILED }
public sealed record Item(string? Id, string? Sender, bool Mine, long? Time, string Kind, string? Text = null, string? Media = null, int Seconds = 0)
{
    public static readonly string[] Kinds = ["text", "emoji", "photo", "video", "audio", "voice", "sticker", "gif", "file", "link", "post", "reel", "reply", "forwarded", "edited", "attachment", "unknown", "audio-call", "video-call", "missed-call", "reaction", "system", "unsent", "deleted"];
    public bool Event => Array.IndexOf(Kinds, Kind) >= 17;
    public int Role => Mine ? 1 : string.IsNullOrWhiteSpace(Sender) ? 0 : 2;
    public bool Stable => !string.IsNullOrWhiteSpace(Id);
    public string Key => Stable ? "I" + Token.Hash(Id!) : "F" + Token.Hash(System.Text.Json.JsonSerializer.Serialize(new { Sender, Mine, Time, Kind, Text, Media }));
    public void Validate()
    {
        if (!Kinds.Contains(Kind) || Id?.Length > 1024 || Sender?.Length > 200 || Text?.Length > 200000 || Media?.Length > 8192 || Time is < 0 or > 253402300799999 || Seconds < 0) throw new InvalidDataException("Invalid message");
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
public record Frame(string Route, Item[] Rows, bool Bottom, bool Top, bool Evidence, bool Busy, bool Reverse, double Position = 0, double Height = 0);
public record Checkpoint(string Id, string Thread, string Mode, string[] Latest, string[] Previous, long Total = 0, long Mine = 0, long Other = 0, long Unknown = 0, long Duplicates = 0, bool Ambiguous = false, long Seconds = 0, string State = "CREATED", long Updated = 0, string? Cursor = null, long? Oldest = null, long? Newest = null, long LastProgress = 0)
{
    public static Checkpoint New(string thread, string mode = "Count") => new(Guid.NewGuid().ToString("N"), thread, mode, [], []);
    public bool Balanced => Total == Mine + Other + Unknown;
}
public record Alignment(int Shared, int Take, bool Gap, bool Uncertain);
public static class MessageIdentityEngine
{
    // DOM order is oldest first. Older windows end with the previous window's prefix.
    public static Alignment Align(string[] before, string[] current)
    {
        if (current.Length == 0) return new(0, 0, true, true);
        if (before.Length == 0) return new(0, current.Length, false, current.Any(x => x.StartsWith('F')));
        int[] fail = new int[before.Length];
        for (int i = 1, k = 0; i < before.Length; i++)
        {
            while (k > 0 && before[k] != before[i]) k = fail[k - 1];
            if (before[k] == before[i]) k++;
            fail[i] = k;
        }
        int n = 0;
        foreach (var x in current)
        {
            while (n > 0 && (n == before.Length || before[n] != x)) n = fail[n - 1];
            if (before[n] == x) n++;
        }
        if (n == 0 && before.All(x => x.StartsWith('I')) && current.All(x => x.StartsWith('I')))
        {
            // A recycled window may lose either edge. Accept only an ordered interior
            // run with at least two distinct anchors, and flag its coverage.
            var positions = new Dictionary<string, int>();
            for (int j = 0; j < before.Length; j++) if (!positions.TryAdd(before[j], j)) return new(0, 0, true, true);
            int first = Array.FindIndex(current, positions.ContainsKey);
            if (first >= 0 && current.Length - first >= 2)
            {
                int pos = positions[current[first]];
                if (current.Length - first <= before.Length - pos && current.AsSpan(first).SequenceEqual(before.AsSpan(pos, current.Length - first)))
                    return new(current.Length - first, first, false, true);
            }
        }
        return new(n, current.Length - n, n == 0, n == 0 || current.Any(x => x.StartsWith('F')));
    }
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
    public volatile bool Paused;
    public volatile int Interval = 550;
    public async Task Wait(int ms, CancellationToken ct)
    {
        await Delay(ms, ct);
        while (Paused) await Task.Delay(200, ct);
        ct.ThrowIfCancellationRequested();
    }
}
