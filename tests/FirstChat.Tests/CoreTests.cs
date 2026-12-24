using Xunit;
using Newtonsoft.Json.Linq;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
namespace FirstChat.Tests;

public class CoreTests : IDisposable
{
    const string T = "https://www.facebook.com/messages/e2ee/t/42";
    readonly string folder = Directory.CreateTempSubdirectory("fc-test-").FullName;
    string Db => Path.Combine(folder, "test.db");
    public void Dispose() => Directory.Delete(folder, true);
    static Item M(int i) => new("id" + i, i % 2 == 0 ? "You" : "Example", i % 2 == 0, 1700000000000 + i * 60000L, "text", "private text");
    static Item[] Rows(int begin, int n) => Enumerable.Range(begin, n).Select(M).ToArray();
    static Frame F(int b, int n, bool bottom = false, bool top = false, bool evidence = false) => new(T, Rows(b, n), bottom, top, evidence, false, false);
    sealed class Fake(params Frame[] frames) : IConversationAdapter
    {
        int i;
        public int Moves;
        public Task<Frame> ObserveAsync(string thread, CancellationToken ct) => Task.FromResult(frames[Math.Min(i++, frames.Length - 1)]);
        public Task MoveAsync(string t, string action, CancellationToken ct) { Moves++; return Task.CompletedTask; }
    }
    [Theory]
    [InlineData("photo", null)]
    [InlineData("link", "https://example.org/story")]
    [InlineData("reel", "https://www.facebook.com/share/r/demo")]
    [InlineData("reel", "https://www.instagram.com/reels/demo")]
    public void SameMediaSeparateSendsAndRepeatedPreview(string kind, string? url)
    {
        var json = new JObject { ["content"] = "same caption" };
        if (url == null) json["photos"] = new JArray(new JObject(), new JObject());
        else json["share"] = new JObject { ["link"] = url };
        var first = Importer.Parse(json, "") with { Id = "a", Mine = true };
        Assert.Equal(kind, first.Kind);
        using var db = new Store(Db);
        var cp = db.Commit(Checkpoint.New(T), [first], []);
        cp = db.Commit(cp, [first with { Kind = "text" }, first with { Id = "b" },
            first with { Id = "c", Mine = false, Sender = "Example" }], []);
        Assert.Equal(3, cp.Total);
        Assert.Equal(2, cp.Mine);
        Assert.Equal(1, cp.Other);
        Assert.Equal(1, cp.Duplicates);
        Assert.True(cp.Balanced);
    }
    static ScanControl Fast() => new() { Delay = (_, ct) => Task.CompletedTask };
    [Theory]
    [InlineData("https://www.facebook.com/messages/t/1", true)]
    [InlineData(T, true)]
    [InlineData("https://www.messenger.com/t/test", true)]
    [InlineData("https://facebook.com.example.org/messages/t/1", false)]
    [InlineData("http://facebook.com/messages/t/1", false)]
    [InlineData("https://example.com/t/1", false)]
    [InlineData("https://www.facebook.com/login", false)]
    [InlineData("https://www.facebook.com:4430/messages/t/1", false)]
    public void Routes(string path, bool allowed) => Assert.Equal(allowed, Token.Thread(path) != null);
    [Theory]
    [InlineData("photos", "photo")]
    [InlineData("videos", "video")]
    [InlineData("gifs", "gif")]
    [InlineData("audio_files", "voice")]
    [InlineData("files", "file")]
    [InlineData("attachments", "attachment")]
    public void CaptionAndManyAttachments(string prop, string kind)
    {
        var json = new JObject { ["content"] = "caption", [prop] = new JArray(new JObject(), new JObject()) };
        Assert.Equal(kind, Importer.Parse(json, "").Kind);
    }
    [Theory]
    [InlineData("unsent")]
    [InlineData("deleted")]
    [InlineData("system")]
    [InlineData("reaction")]
    [InlineData("missed-call")]
    [InlineData("video-call")]
    [InlineData("audio-call")]
    public void Events(string kind)
    {
        var item = Importer.Parse(new JObject { ["type"] = kind }, "");
        Assert.Equal(kind, item.Kind); Assert.True(item.Event);
    }
    [Theory]
    [InlineData("message_1.json", true)]
    [InlineData("a/message_1.json", true)]
    [InlineData("../out", false)]
    [InlineData(@"c:\test", false)]
    [InlineData("/root", false)]
    public void Archives(string name, bool safe) => Assert.Equal(safe, Importer.SafeEntry(name));
    [Fact]
    public void MultipleIdenticalWithoutIds()
    {
        var hi = new Item(null, "A", false, null, "text", "Hi"); var a = Enumerable.Repeat(hi.Key, 3).ToArray();
        Assert.Equal(3, MessageIdentityEngine.Align([], a).Take);
        Assert.Equal(0, MessageIdentityEngine.Align(a, a).Take);
        Assert.True(MessageIdentityEngine.Align(a, a).Uncertain);
    }
    [Fact] public void Batches() { Assert.Equal(2, MessageIdentityEngine.Align(["Ic", "Id", "Ie"], ["Ia", "Ib", "Ic", "Id"]).Take); }
    [Fact] public void InteriorOverlap() { var m = MessageIdentityEngine.Align(["I1", "I2", "I3", "I4"], ["I0", "I2", "I3"]); Assert.False(m.Gap); Assert.True(m.Uncertain); Assert.Equal(1, m.Take); }
    [Fact] public void ReversedAnchorFails() { Assert.True(MessageIdentityEngine.Align(["I1", "I2", "I3"], ["I0", "I3", "I2"]).Gap); }
    [Fact] public void Gap() { Assert.True(MessageIdentityEngine.Align(["Ia"], ["Ib"]).Gap); }
    [Fact]
    public void MissingSenderAndDuplicate()
    {
        using var store = new Store(Db);
        var cp = store.Commit(Checkpoint.New(T), [M(0), M(0), M(1), M(2) with { Mine = false, Sender = null }], []);
        Assert.True(cp.Balanced); Assert.Equal((3L, 1L, 1L, 1L, 1L), (cp.Total, cp.Mine, cp.Other, cp.Unknown, cp.Duplicates));
    }
    [Fact]
    public void CheckpointAndRollback()
    {
        var c = Checkpoint.New(T);
        using (var store = new Store(Db))
        {
            c = store.Commit(c, Rows(0, 1), ["x"]);
            Assert.Throws<InvalidDataException>(() => store.Commit(c, [M(1), M(2) with { Kind = "invalid" }], []));
            Assert.False(store.Has(c.Id, M(1).Key));
            Assert.Throws<InvalidOperationException>(() => store.Commit(c with { Total = 0 }, [], []));
        }
        using (var restored = new Store(Db)) { Assert.Equal(1, restored.Read(c.Id)!.Total); Assert.Equal(1, restored.Commit(c, Rows(0, 1), []).Total); }
        var contents = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Db)); Assert.DoesNotContain("private text", contents); Assert.DoesNotContain(T, contents);
    }
    [Fact]
    public void VersionForwardGuard()
    {
        using (var conn = new SqliteConnection("Pooling=False;Data Source=" + Db)) { conn.Open(); using var cmd = conn.CreateCommand(); cmd.CommandText = "PRAGMA user_version=3"; cmd.ExecuteNonQuery(); }
        Assert.Throws<InvalidDataException>(() => new Store(Db));
    }
    [Fact] public void FreshSchemaReopens() { using (var s = new Store(Db)) s.Setting("k", "v"); using var reopened = new Store(Db); Assert.Equal("v", reopened.Setting("k")); }
    [Fact]
    public async Task SlowEmptyThenRecovery()
    {
        using var store = new Store(Db); var first = F(3, 5, true); var fake = new Fake(F(0, 0), first with { Busy = true }, first, first, first, F(0, 5, false, true, true));
        var cp = await new Counter(fake, store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(8, cp.Total); Assert.Equal(4, cp.Other); Assert.Equal("COMPLETED", cp.State);
    }
    [Fact]
    public async Task NeverAcceptFalseStart()
    {
        using var store = new Store(Db); var f = new Fake(F(1, 1, true, true, false));
        var cp = await new Counter(f, store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal("STALLED", cp.State);
    }
    [Fact]
    public async Task RejectSwitch()
    {
        using var store = new Store(Db); var f = new Fake(F(0, 1) with { Route = T + "1" });
        var cp = await new Counter(f, store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default); Assert.Equal("WAITING_FOR_CONVERSATION", cp.State);
    }
    [Fact]
    public async Task MissingSegment()
    {
        using var store = new Store(Db); var end = F(8, 3, true);
        var cp = await new Counter(new Fake(end, end, end, F(0, 2, false, true, true)), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(3, cp.Total); Assert.Equal("STALLED", cp.State);
    }
    [Fact]
    public async Task ReopenAndSeek()
    {
        var end = F(6, 5, true); var cp = Checkpoint.New(T);
        using (var s = new Store(Db)) cp = s.Commit(cp, end.Rows, end.Rows.Select(x => x.Key).ToArray());
        using var store = new Store(Db);
        var result = await new Counter(new Fake(end, end, end, F(3, 6), F(0, 6, false, true, true)), store, Fast(), _ => { }).Run(store.Read(cp.Id)!, false, default);
        Assert.Equal(11, result.Total); Assert.Equal("COMPLETED", result.State);
    }
    [Fact]
    public async Task NewArrivalsExcluded()
    {
        var end = F(4, 4, true); using var store = new Store(Db);
        var result = await new Counter(new Fake(end, end, end, F(0, 10, false, true, true)), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(8, result.Total);
    }
    [Fact]
    public async Task Increment()
    {
        using var store = new Store(Db); var rows = Rows(0, 5); var keys = rows.Select(x => x.Key).ToArray();
        var start = store.Commit(Checkpoint.New(T) with { State = "COMPLETED", Latest = keys }, rows, keys);
        var cp = await new Counter(new Fake(F(2, 6, true)), store, Fast(), _ => { }).Run(start, false, default, true);
        Assert.Equal(8, cp.Total); Assert.Equal(4, cp.Mine);
    }
    [Fact]
    public async Task CancelWhilePaused()
    {
        using var store = new Store(Db); using var cancel = new CancellationTokenSource(50);
        var cp = await new Counter(new Fake(F(0, 1, true)), store, new() { Paused = true }, _ => { }).Run(Checkpoint.New(T), false, cancel.Token);
        Assert.Equal("CANCELLED", cp.State);
    }
    [Fact]
    public void BengaliExport()
    {
        var file = Path.Combine(folder, "message_1.json");
        File.WriteAllText(file, """{"thread_path":"demo","messages":[{"id":"1","sender_name":"আমি","content":"হ্যালো"},{"id":"1","content":"হ্যালো"},{"id":"2","photos":[{},{}]},{"id":"3","replied_to_message":{"id":"1"}},{"id":"4","is_edited":true}]}""");
        using var store = new Store(Db); var cp = Importer.Analyze([file], store, "আমি", true, _ => { }, default);
        Assert.Equal(4, cp.Total); Assert.Equal(1, cp.Mine); Assert.Equal(1, cp.Duplicates);
        Assert.Equal(1, Analytics.Compute(store, cp, false).Types["reply"]);
    }
    [Fact]
    public void MixedExport()
    {
        var file = Path.Combine(folder, "test.zip");
        using (var z = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            for (int i = 1; i <= 2; i++) { using var writer = new StreamWriter(z.CreateEntry($"message_{i}.json").Open()); writer.Write("{\"thread_id\":" + i + ",\"messages\":[]}"); }
        }
        using var store = new Store(Db);
        Assert.Throws<InvalidDataException>(() => Importer.Analyze([file], store, "", false, _ => { }, default));
        Assert.Empty(store.Recent());
    }
}
