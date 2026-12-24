using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Diagnostics;
namespace FirstChat;

public static class Importer
{
    record Source(string Name, Func<Stream> Open);
    public static bool SafeEntry(string name) => !string.IsNullOrWhiteSpace(name) && !name.StartsWith('/') && !name.Contains(':') && !name.Contains('\\') && !name.Split('/').Any(x => x == "..");
    static string Decode(string s)
    {
        if (s.Contains('à') && s.All(c => c <= 255))
        {
            try { var decoded = new UTF8Encoding(false, true).GetString(Encoding.Latin1.GetBytes(s)); if (decoded.Any(x => x > 127)) return decoded; } catch (DecoderFallbackException) { }
        }
        return s.Normalize().Trim();
    }
    public static Item Parse(JObject obj, string self)
    {
        string? Get(string k) => obj[k]?.Type == JTokenType.String ? (string?)obj[k] : null;
        bool Has(string k) => obj[k] is JArray { Count: > 0 };
        string? sender = Get("sender_name") is string raw ? Decode(raw) : null;
        var kind = (Get("type") ?? Get("event_type") ?? "").ToLowerInvariant();
        string? link = obj["share"] is JObject share ? share["link"]?.ToString() : null;
        string text = Get("content") ?? "";
        long? time = long.TryParse(obj["timestamp_ms"]?.ToString(), out long ts) && ts > 0 && ts < 253402300800000 ? ts : null;
        int seconds = int.TryParse(obj["call_duration"]?.ToString(), out int d) ? Math.Max(0, d) : 0;
        string media = kind switch
        {
            _ when obj.Value<bool?>("is_unsent") == true || kind == "unsent" => "unsent",
            _ when obj.Value<bool?>("is_deleted") == true || kind == "deleted" => "deleted",
            _ when obj["call_duration"] != null || kind.Contains("call") => (Get("call_type") ?? kind).ToLowerInvariant() switch { var k when k.Contains("missed") => "missed-call", var k when k.Contains("video") => "video-call", _ => "audio-call" },
            "reaction" => "reaction",
            "subscribe" or "unsubscribe" or "notification" or "system" or "event" => "system",
            _ when Regex.IsMatch(link ?? text, @"^https?://(?:[\w-]+\.)*(?:facebook|instagram)\.com/(?:share/r|reels?)/", RegexOptions.IgnoreCase) => "reel",
            _ when link?.Contains("/posts/") == true => "post",
            _ when obj["share"] != null || Regex.IsMatch(text, @"^https?://\S+$") => "link",
            _ when Has("photos") => "photo",
            _ when Has("videos") => "video",
            _ when Has("audio_files") || Has("audioFiles") || kind is "voice_note" or "voice_message" or "audio_message" or "voice-message" or "ptt" => "voice",
            _ when Has("gifs") => "gif",
            _ when Has("files") => "file",
            _ when obj["sticker"] != null => "sticker",
            _ when obj["replied_to_message"] != null => "reply",
            _ when obj.Value<bool?>("is_forwarded") == true => "forwarded",
            _ when obj.Value<bool?>("is_edited") == true => "edited",
            _ when Has("attachments") => "attachment",
            _ when text.Length > 0 => Regex.IsMatch(text, @"^[\p{So}\p{Cs}\s\uFE0F\u200D]+$") ? "emoji" : "text",
            _ when Item.Kinds.Contains(kind) => kind,
            _ => "system"
        };
        return new((obj["message_id"] ?? obj["id"])?.ToString(), sender, !string.IsNullOrWhiteSpace(self) && string.Equals(sender, self.Trim(), StringComparison.OrdinalIgnoreCase), time, media, Seconds: seconds, PhotoCount: (obj["photos"] as JArray)?.Count ?? 0);
    }
    static string Read(Source file, Action<JObject>? each, CancellationToken ct)
    {
        using var input = file.Open(); using var reader = new JsonTextReader(new StreamReader(input, new UTF8Encoding(false, true))) { DateParseHandling = DateParseHandling.None, MaxDepth = 64 };
        string thread = ""; bool found = false;
        if (!reader.Read() || reader.TokenType != JsonToken.StartObject) throw new InvalidDataException();
        while (reader.Read() && reader.TokenType != JsonToken.EndObject)
        {
            ct.ThrowIfCancellationRequested();
            if (reader.TokenType != JsonToken.PropertyName) throw new InvalidDataException();
            var key = reader.Value?.ToString(); if (!reader.Read()) throw new InvalidDataException();
            if (key is "thread_path" or "thread_id")
            {
                var token = JToken.ReadFrom(reader);
                if (key == "thread_path" || thread.Length == 0) thread = token.ToString(Formatting.None);
            }
            else if (key == "messages" && reader.TokenType == JsonToken.StartArray)
            {
                if (found) throw new InvalidDataException(); found = true;
                while (reader.Read() && reader.TokenType != JsonToken.EndArray)
                {
                    ct.ThrowIfCancellationRequested();
                    if (reader.TokenType != JsonToken.StartObject) throw new InvalidDataException();
                    if (each == null) reader.Skip(); else each(JObject.Load(reader));
                }
            }
            else reader.Skip();
        }
        if (!found || reader.TokenType != JsonToken.EndObject || reader.Read()) throw new InvalidDataException();
        return thread;
    }
    public static Checkpoint Analyze(string[] inputs, Store store, string self, bool names, Action<ProgressInfo> report, CancellationToken ct)
    {
        using var archive = inputs.Length == 1 && inputs[0].EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? ZipFile.OpenRead(inputs[0]) : null;
        var pattern = new Regex(@"^message_(\d+)\.json$", RegexOptions.IgnoreCase);
        var files = new List<Source>();
        if (archive != null)
        {
            foreach (var entry in archive.Entries)
            {
                if (!SafeEntry(entry.FullName)) throw new InvalidDataException();
                if (!pattern.IsMatch(entry.Name)) continue;
                if (entry.Length > 8L * 1024 * 1024 * 1024 || entry.Length > Math.Max(1, entry.CompressedLength) * 500) throw new InvalidDataException();
                files.Add(new(entry.Name, entry.Open));
            }
        }
        else foreach (string path in inputs)
        {
            if (Directory.Exists(path))
            {
                foreach (var f in Directory.EnumerateFiles(path, "message_*.json").Where(f => pattern.IsMatch(Path.GetFileName(f)))) files.Add(new(Path.GetFileName(f), () => File.OpenRead(f)));
            }
            else files.Add(new(Path.GetFileName(path), () => File.OpenRead(path)));
        }
        if (files.Count is 0 or > 10000) throw new InvalidDataException();
        var parts = files.Select(f => pattern.Match(f.Name)).Where(x => x.Success).Select(x => int.Parse(x.Groups[1].Value)).Order().ToArray();
        if (parts.Distinct().Count() != parts.Length) throw new InvalidDataException("Mixed or duplicate parts");
        var keys = files.Select(f => Read(f, null, ct)).Distinct().ToArray();
        if (keys.Length != 1 || files.Count > 1 && keys[0] is "" or "null" or "[]" or "\"\"") throw new InvalidDataException("Use one thread");
        bool missing = !parts.SequenceEqual(Enumerable.Range(1, files.Count));
        var cp = Checkpoint.New("export:" + Token.Hash(keys[0]), "Import") with { State = "PROCESSING_MESSAGES", Ambiguous = missing };
        var watch = Stopwatch.StartNew(); var batch = new List<Item>(2000);
        void Flush()
        {
            cp = store.Commit(cp with { Seconds = (long)watch.Elapsed.TotalSeconds }, batch, [], names, ct);
            batch.Clear(); report(new(cp, "Importing local records"));
        }
        try
        {
            foreach (var file in files)
            {
                var key = Read(file, v => { var item = Parse(v, self);
                    if (store.LogText && v["content"]?.Type == JTokenType.String && !item.Event)
                        item = item with { Text = (string?)v["content"] };
                    batch.Add(item); if (batch.Count == 2000) Flush(); }, ct);
                if (key != keys[0]) throw new InvalidDataException();
            }
            Flush(); return store.Save(cp with { State = cp.Ambiguous ? "PARTIALLY_COMPLETED" : "COMPLETED" });
        }
        catch { store.Forget(cp.Id); throw; }
    }
}
