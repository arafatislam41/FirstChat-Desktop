using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace FirstChat;

public static class Vault
{
    public static byte[] Seal(string s) => ProtectedData.Protect(Encoding.UTF8.GetBytes(s), null, DataProtectionScope.CurrentUser);
    public static string Open(byte[] s) => Encoding.UTF8.GetString(ProtectedData.Unprotect(s, null, DataProtectionScope.CurrentUser));
}
public sealed partial class Store : IDisposable
{
    readonly SqliteConnection db;
    public bool LogText { get; set; }
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Checked = new();
    SqliteTransaction? active;
    public Store(string file)
    {
        db = new(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ToString());
        db.Open();
        if (Convert.ToInt32(Cmd("PRAGMA user_version").ExecuteScalar()) > 1) { db.Dispose(); throw new InvalidDataException("Newer database"); }
        Exec("""
 PRAGMA journal_mode=WAL;
 PRAGMA foreign_keys=ON;
 PRAGMA synchronous=FULL;
 CREATE TABLE IF NOT EXISTS sessions(id TEXT PRIMARY KEY,topic TEXT,updated INTEGER,state TEXT,data BLOB);
 CREATE INDEX IF NOT EXISTS recent ON sessions(topic,updated DESC);
 CREATE TABLE IF NOT EXISTS records(session TEXT REFERENCES sessions(id) ON DELETE CASCADE, mid TEXT, role INTEGER, who TEXT, stamp INTEGER,kind TEXT, seconds INTEGER,event INTEGER, PRIMARY KEY(session,mid)) WITHOUT ROWID;
 CREATE INDEX IF NOT EXISTS chronology ON records(session,stamp);
 CREATE TABLE IF NOT EXISTS names(session TEXT REFERENCES sessions(id) ON DELETE CASCADE,who TEXT,label BLOB,PRIMARY KEY(session,who));
 CREATE TABLE IF NOT EXISTS journal(session TEXT REFERENCES sessions(id) ON DELETE CASCADE,mid TEXT,body BLOB NOT NULL,PRIMARY KEY(session,mid)) WITHOUT ROWID;
 CREATE TABLE IF NOT EXISTS albums(session TEXT, mid TEXT, items INTEGER NOT NULL,
     PRIMARY KEY(session,mid), FOREIGN KEY(session,mid) REFERENCES records(session,mid) ON DELETE CASCADE) WITHOUT ROWID;
 CREATE TABLE IF NOT EXISTS order_windows(session TEXT REFERENCES sessions(id) ON DELETE CASCADE,
     ordinal INTEGER NOT NULL, ids TEXT NOT NULL, PRIMARY KEY(session,ordinal)) WITHOUT ROWID;
 CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY,data BLOB);
 PRAGMA user_version=1;
 """);
        if (!Checked.ContainsKey(file))
        {
            using var health = Cmd("PRAGMA quick_check(1)");
            if ((string?)health.ExecuteScalar() != "ok") { db.Dispose(); throw new InvalidDataException("Database integrity"); }
            Checked.TryAdd(file, true);
        }
    }
    SqliteCommand Cmd(string sql, params object?[] args)
    {
        var c = db.CreateCommand(); c.CommandText = sql; if (active?.Connection != null) c.Transaction = active;
        for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("$p" + i, args[i] ?? DBNull.Value);
        return c;
    }
    void Exec(string sql, params object?[] args) { using var c = Cmd(sql, args); c.ExecuteNonQuery(); }
    public void Setting(string key, string value) => Exec("INSERT OR REPLACE INTO settings VALUES($p0,$p1)", key, Vault.Seal(value));
    public string? Setting(string key) => Cmd("SELECT data FROM settings WHERE k=$p0", key).ExecuteScalar() is byte[] b ? Vault.Open(b) : null;
    public void Forget(string id) => Exec("DELETE FROM sessions WHERE id=$p0", id);
    public void Prune(int days) { if (days > 0) Exec("DELETE FROM sessions WHERE updated<$p0", DateTimeOffset.UtcNow.AddDays(-days).ToUnixTimeSeconds()); }
    public void Clear(bool all = false) { Exec("DELETE FROM sessions"); if (all) Exec("DELETE FROM settings"); Exec("PRAGMA wal_checkpoint(TRUNCATE); VACUUM;"); }
    public Checkpoint? Read(string id) => Cmd("SELECT data FROM sessions WHERE id=$p0", id).ExecuteScalar() is byte[] b ? JsonSerializer.Deserialize<Checkpoint>(Vault.Open(b)) : null;
    public List<Checkpoint> Recent()
    {
        using var c = Cmd("SELECT data FROM sessions WHERE state <> 'VERIFYING' ORDER BY updated DESC,rowid DESC LIMIT 200"); using var r = c.ExecuteReader();
        List<Checkpoint> rows = []; while (r.Read()) rows.Add(JsonSerializer.Deserialize<Checkpoint>(Vault.Open((byte[])r[0]))!); return rows;
    }
    static void CheckProgress(Checkpoint? prior, Checkpoint next)
    {
        if (prior == null && next.Revision != 0 || prior != null && (prior.Revision != next.Revision || prior.Thread != next.Thread || prior.Total != next.Total ||
            !prior.Previous.SequenceEqual(next.Previous) || !prior.Latest.SequenceEqual(next.Latest)))
            throw new InvalidOperationException("Stale checkpoint");
    }
    public Checkpoint Save(Checkpoint a)
    {
        using var tx = db.BeginTransaction();
        active = tx;
        CheckProgress(Read(a.Id), a);
        var saved = Write(a);
        tx.Commit();
        return saved;
    }
    Checkpoint Write(Checkpoint a)
    {
        a = a with { Revision = a.Revision + 1, Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        Exec("INSERT INTO sessions VALUES($p0,$p1,$p2,$p3,$p4) ON CONFLICT(id) DO UPDATE SET state=excluded.state,updated=excluded.updated,data=excluded.data", a.Id, Token.Hash(a.Thread), a.Updated, a.State, Vault.Seal(JsonSerializer.Serialize(a)));
        return a;
    }
    public Checkpoint Commit(Checkpoint a, IReadOnlyList<Item> batch, string[] boundary, bool names = false, CancellationToken ct = default, string[]? latest = null, string[]? confirmed = null, IReadOnlyList<Item>? corrections = null, string[]? verifiedOrder = null)
    {
        using var tx = db.BeginTransaction();
        active = tx; var prior = Read(a.Id);
        CheckProgress(prior, a);
        if (corrections is { Count: > 0 })
            a = ApplyCorrections(a, corrections) ?? throw new CoverageException("Unverified media correction");
        if (latest != null)
        {
            if(a.StartupConflict || a.StartupExtra is {Length:>0} || a.StartupWindows is {Length:>0})
                throw new CoverageException("Unverified startup messages");
            a = a with { Latest = latest, StartTip = null, StartupMissing=0 };
        }
        if (prior == null) Write(a);
        using var log = LogText ? Cmd("INSERT INTO journal VALUES($p0,$p1,$p2)", a.Id, "", Array.Empty<byte>()) : null;
        using var insert = Cmd("INSERT INTO records VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7) ON CONFLICT(session,mid) DO NOTHING", a.Id, "", 0, "", 0L, "", 0, 0);
        insert.Transaction = tx; insert.Prepare();
        long logged = a.Logged, photos = a.Photos;
        long voices = a.Voices, calls = a.Calls, shares = a.Shares;
        long mine = a.Mine, other = a.Other, unknown = a.Unknown, duplicates = a.Duplicates; bool uncertain = a.Ambiguous;
        long? oldest = a.Oldest, newest = a.Newest; var people = new Dictionary<string, string>();
        foreach (var row in batch)
        {
            ct.ThrowIfCancellationRequested(); row.Validate();
            string who = row.Role switch { 0 => "unknown", 1 => "self", _ => row.Sender! };
            if (!people.TryGetValue(who, out string? hash))
            {
                hash = Token.Hash((a.ParticipantScope ?? a.Id) + ":" + who); people[who] = hash;
                if (names && row.Role == 2) Exec("INSERT OR IGNORE INTO names VALUES($p0,$p1,$p2)", a.Id, hash, Vault.Seal(who));
            }
            if (!row.Stable) uncertain = true;
            var p = insert.Parameters;
            p[1].Value = row.Stable ? row.Key : Guid.NewGuid().ToString("N"); p[2].Value = row.Role; p[3].Value = hash;
            p[4].Value = row.Time is long t ? t : DBNull.Value; p[5].Value = row.Kind; p[6].Value = row.Seconds; p[7].Value = row.Event ? 1 : 0;
            if (insert.ExecuteNonQuery() == 0)
            {
                duplicates++;
                if (a.Mode == "Import")
                {
                    using var existing = Cmd("SELECT role,kind,who FROM records WHERE session=$p0 AND mid=$p1", a.Id, row.Key);
                    using var read = existing.ExecuteReader();
                    if (!read.Read()) throw new InvalidDataException("Missing imported record");
                    var kind = read.GetString(1);
                    bool sameSender = read.GetInt32(0) == row.Role && read.GetString(2) == hash;
                    read.Close();
                    if (!sameSender) uncertain = true;
                    else if (MessageIdentityEngine.Promotion(kind, row.Kind))
                    {
                        Exec("UPDATE records SET kind=$p2 WHERE session=$p0 AND mid=$p1",a.Id,row.Key,row.Kind);
                        if (row.Kind == "voice") voices++;
                        if (row.Kind == "photo") photos += SaveAlbum(a.Id,row);
                        a = MediaCounts(a,kind,row.Kind);
                        if (MessageIdentityEngine.Share(row.Kind) && !MessageIdentityEngine.Share(kind)) shares++;
                    }
                    else if (kind == "photo" && row.Kind == "photo" && row.PhotoCount > 1)
                    {
                        int old = AlbumSize(a.Id,row.Key);
                        if (row.PhotoCount > old) photos += SaveAlbum(a.Id,row) - old;
                    }
                    else if (kind != row.Kind && !MessageIdentityEngine.Promotion(row.Kind, kind)) uncertain = true;
                }
                continue;
            }
            if (row.Kind is "audio-call" or "video-call" or "missed-call") calls++;
            if (row.Event) continue;
            if (row.Kind == "voice") voices++;
            if (MessageIdentityEngine.Share(row.Kind)) shares++;
            if (row.Kind == "photo") photos += SaveAlbum(a.Id,row);
            if (MessageIdentityEngine.Share(row.Kind)) a = MediaCounts(a,null,row.Kind);
            if (log != null && !string.IsNullOrWhiteSpace(row.Text))
            {
                log.Parameters[1].Value = p[1].Value;
                log.Parameters[2].Value = Vault.Seal(row.Text);
                logged += log.ExecuteNonQuery();
            }
            if (row.Time is long ts) { oldest = Math.Min(oldest ?? ts, ts); newest = Math.Max(newest ?? ts, ts); }
            switch (row.Role) { case 1: mine++; break; case 2: other++; break; default: unknown++; break; }
        }
        if (a.StartupPrefix is {Length:>0} prefix && batch.Count>0)
        {
            var wanted=prefix.ToHashSet();
            var returned=batch.Select(x=>x.Key).Where(wanted.Contains).ToArray();
            // A displaced prefix was seen before the first committed row.
            // An interior repair may never consume it, even in a full review.
            if(returned.Length>0 && a.Previous.Length>0 && (boundary.Length<=batch.Count ||
                boundary[batch.Count]!=a.Previous[0] ||
                !batch.Select(x=>x.Key).SequenceEqual(boundary.Take(batch.Count))))
                throw new CoverageException("Displaced startup messages must precede the saved edge");
            if(!prefix.TakeLast(returned.Length).SequenceEqual(returned))
                throw new CoverageException("Changed startup order");
            if(returned.Length>0)
                a=a with {StartupPrefix=returned.Length==prefix.Length ? null : prefix[..^returned.Length]};
        }
        // Clear the obligation only in a transaction containing all its records.
        if (a.Rendering != null && confirmed is { Length: > 0 } && AllKnown(a.Id, confirmed))
            a = a with { Rendering = null };
        if (boundary.Length > 0 && a.Mode is "Count" or "Scroll" && batch.Count > 0)
        {
            // Record only stable hashed IDs, in the same transaction as the
            // count. For a prepend only one shared endpoint is needed.
            if (!uncertain && duplicates==a.Duplicates && batch.All(x=>x.Stable))
            {
                var order=verifiedOrder ?? (a.Previous.Length==0 ? batch.Select(x=>x.Key).ToArray() :
                    batch.Select(x=>x.Key).SequenceEqual(boundary.Take(batch.Count))
                        ? boundary.Take(batch.Count+1).ToArray() : boundary);
                if(order.Length>1)
                {
                    a=a with { OrderWindows=a.OrderWindows+1 };
                    Exec("INSERT INTO order_windows VALUES($p0,$p1,$p2)",a.Id,a.OrderWindows,JsonSerializer.Serialize(order));
                }
            }
            a = a with { Batches = a.Batches + 1, Anchors = (a.Anchors ?? []).Prepend(boundary.Take(6).ToArray()).Take(12).ToArray() };
        }
        var next = Write(a with { Photos = photos, Logged = logged, Voices = voices, Calls = calls, Shares = shares, Total = mine + other + unknown, Oldest = oldest, Newest = newest, LastProgress = mine + other + unknown > a.Total ? DateTimeOffset.UtcNow.ToUnixTimeSeconds() : a.LastProgress, Mine = mine, Other = other, Unknown = unknown, Duplicates = duplicates, Previous = boundary, Ambiguous = uncertain });
        ct.ThrowIfCancellationRequested(); tx.Commit(); return next;
    }
    public string[] Messages(string session, int offset = 0)
    {
        using var c = Cmd("SELECT j.body FROM journal j JOIN records r USING(session,mid) WHERE j.session=$p0 ORDER BY r.stamp DESC,j.mid LIMIT 25 OFFSET $p1", session, offset);
        using var r = c.ExecuteReader();
        var values = new List<string>();
        while (r.Read()) values.Add(Vault.Open((byte[])r[0]));
        return values.ToArray();
    }
    public void DeleteMessages(string session)
    {
        using var tx = db.BeginTransaction();
        active = tx;
        Exec("DELETE FROM journal WHERE session=$p0", session);
        if (Read(session) is { Logged: > 0 } saved) Write(saved with { Logged = 0 });
        tx.Commit();
    }

    public Checkpoint SeedHybrid(string source, string route)
    {
        using var tx = db.BeginTransaction();
        active = tx;
        var saved = Read(source) ?? throw new InvalidDataException();
        if (saved.Mode != "Import" || saved.State != "COMPLETED" || saved.Ambiguous || saved.Total < 3 ||
           (Token.Thread(route) != route && route != "https://fixture.invalid/t/test"))
            throw new InvalidDataException();
        using var missing = Cmd("SELECT 1 FROM records WHERE session=$p0 AND (stamp IS NULL OR mid NOT LIKE 'I%') LIMIT 1", source);
        if (missing.ExecuteScalar() != null) throw new InvalidDataException("No reliable timeline");
        using var c = Cmd("SELECT mid,stamp FROM records WHERE session=$p0 ORDER BY stamp DESC LIMIT 4", source);
        var ids = new List<string>();
        using (var reader = c.ExecuteReader())
        {
            long? prev = null;
            while (reader.Read())
            {
                if (reader.GetInt64(1) == prev) throw new InvalidDataException("Ambiguous edge");
                prev = reader.GetInt64(1);
                ids.Add(reader.GetString(0));
            }
        }
        var seed = Write(saved with { Id = Guid.NewGuid().ToString("N"), Thread = route, Mode = "Hybrid", Logged = 0, ParticipantScope = source, State = "VERIFYING", Latest = ids.Take(3).Reverse().ToArray() });
        Exec("INSERT INTO records SELECT $p0,mid,role,who,stamp,kind,seconds,event FROM records WHERE session=$p1", seed.Id, source);
        Exec("INSERT INTO albums SELECT $p0,mid,items FROM albums WHERE session=$p1", seed.Id, source);
        tx.Commit();
        return seed;
    }
    // A player that finishes rendering may clarify the type of an already
    // counted message. An event or sender change cannot use this path.
    static Checkpoint MediaCounts(Checkpoint a, string? oldKind, string kind) => a with
    {
        PhotoMessages = a.PhotoMessages + (kind == "photo" ? 1 : 0),
        Links = a.Links + (kind == "link" ? 1 : 0) - (oldKind == "link" ? 1 : 0),
        Reels = a.Reels + (kind == "reel" ? 1 : 0)
    };
    int AlbumSize(string session,string key)
    {
        using var read = Cmd("SELECT items FROM albums WHERE session=$p0 AND mid=$p1",session,key);
        return Convert.ToInt32(read.ExecuteScalar() ?? 1);
    }
    int SaveAlbum(string session,Item row)
    {
        if (row.PhotoCount > 1 && row.Stable)
            Exec("INSERT OR REPLACE INTO albums VALUES($p0,$p1,$p2)",session,row.Key,row.PhotoCount);
        return Math.Max(1,row.PhotoCount);
    }
    public Checkpoint? ConfirmVoice(Checkpoint cp, Item row) => row.Kind == "voice" ? ConfirmMedia(cp, row) : null;
    public Checkpoint? ConfirmMedia(Checkpoint cp, Item row) => ConfirmBatch(cp, [row]);

    public Checkpoint? ConfirmBatch(Checkpoint cp, IReadOnlyList<Item> changes)
    {
        if (changes.Count == 0) return null;
        using var tx = db.BeginTransaction();
        active = tx;
        CheckProgress(Read(cp.Id), cp);
        if (ApplyCorrections(cp, changes) is not { } corrected) return null;
        var updated = Write(corrected);
        tx.Commit();
        return updated;
    }

    // The caller owns the transaction, including any newly recovered rows.
    Checkpoint? ApplyCorrections(Checkpoint cp, IReadOnlyList<Item> changes)
    {
        foreach (var row in changes)
        {
            if (!row.Stable || row.Event || row.Role == 0) return null;
            row.Validate();
            string who=Token.Hash((cp.ParticipantScope??cp.Id)+":"+(row.Mine?"self":row.Sender));
            using var prior = Cmd("SELECT kind FROM records WHERE session=$p0 AND mid=$p1 AND role=$p2 AND event=0 AND who=$p3", cp.Id, row.Key, row.Role, who);
            if (prior.ExecuteScalar() is not string kind) return null;
            if (kind == "photo" && row.Kind == "photo" && cp.Protocol >= 5)
            {
                int old = AlbumSize(cp.Id,row.Key);
                if (row.PhotoCount <= old) return null;
                cp = cp with { Photos = cp.Photos + SaveAlbum(cp.Id,row) - old, Corrections = cp.Corrections + 1 };
                continue;
            }
            if (!MessageIdentityEngine.Promotion(kind, row.Kind)) return null;
            using var c = Cmd("UPDATE records SET kind=$p3 WHERE session=$p0 AND mid=$p1 AND role=$p2 AND event=0", cp.Id, row.Key, row.Role, row.Kind);
            if (c.ExecuteNonQuery() != 1) return null;
            cp = MediaCounts(cp,kind,row.Kind);
            cp = cp with
            {
                Corrections = cp.Corrections + 1,
                Voices = cp.Voices + (row.Kind == "voice" ? 1 : 0),
                Photos = cp.Photos + (row.Kind == "photo" ? SaveAlbum(cp.Id,row) : 0),
                Shares = cp.Shares + (MessageIdentityEngine.Share(row.Kind) ? 1 : 0) - (MessageIdentityEngine.Share(kind) ? 1 : 0)
            };
        }
        return cp;
    }
    public string? Disagreement(string id, Item row, bool hybrid, string? participantScope = null, int protocol = 5)
    {
        using var c = Cmd("SELECT role,event,kind,who FROM records WHERE session=$p0 AND mid=$p1", id, row.Key);
        using var r = c.ExecuteReader();
        if (!r.Read()) return "missing ID";
        if (r.GetBoolean(1) != row.Event) return "event classification";
        if (r.GetInt32(0) != row.Role || hybrid && row.Role == 0)
            return row.Role == 0 ? "sender unavailable" : r.GetInt32(0) == 0 ? "new sender evidence" : "conflicting sender";
        if (!hybrid && row.Role == 2 && r.GetString(3) != Token.Hash((participantScope??id) + ":" + row.Sender))
            return "conflicting sender";
        string previous = r.GetString(2);
        r.Close();
        if (!hybrid && (MessageIdentityEngine.Promotion(previous, row.Kind) ||
            protocol>=5 && previous == "photo" && row.Kind == "photo" && row.PhotoCount > 1 && row.PhotoCount > AlbumSize(id,row.Key)))
            return "media classification";
        return null;
    }
    public bool MatchesTotals(Checkpoint cp)
    {
        using var c = Cmd("""
            SELECT count(*),coalesce(sum(role=1),0),coalesce(sum(role=2),0),coalesce(sum(role=0),0),
                   coalesce(sum(kind='voice'),0),coalesce(sum(kind IN ('photo','link','reel','post')),0),
                   coalesce(sum(kind='photo'),0),coalesce(sum(kind='link'),0),coalesce(sum(kind='reel'),0)
            FROM records WHERE session=$p0 AND event=0
            """, cp.Id);
        using var r = c.ExecuteReader();
        if (!r.Read() || r.GetInt64(0)!=cp.Total || r.GetInt64(1)!=cp.Mine || r.GetInt64(2)!=cp.Other ||
            r.GetInt64(3)!=cp.Unknown || r.GetInt64(4)!=cp.Voices || r.GetInt64(5)!=cp.Shares) return false;
        if (cp.Protocol < 5) return true;
        if (r.GetInt64(6)!=cp.PhotoMessages || r.GetInt64(7)!=cp.Links || r.GetInt64(8)!=cp.Reels) return false;
        r.Close();
        if (cp.Ambiguous) return true; // Unkeyed imports lack durable per-album IDs.
        using var extras = Cmd("SELECT coalesce(sum(items-1),0) FROM albums WHERE session=$p0",cp.Id);
        return cp.Photos == cp.PhotoMessages + (long)extras.ExecuteScalar()!;
    }
    long Known(string id, string[] keys)
    {
        if (keys.Length == 0) return 0;
        using var c = Cmd("SELECT count(*) FROM records WHERE session=$p0 AND mid IN (SELECT value FROM json_each($p1))", id, JsonSerializer.Serialize(keys));
        return (long)c.ExecuteScalar()!;
    }
    bool HasOrderWindows(Checkpoint saved)
    {
        using var query=Cmd("SELECT count(*) FROM order_windows WHERE session=$p0",saved.Id);
        return (long)query.ExecuteScalar()! == saved.OrderWindows;
    }
    internal bool OrderMatches(Checkpoint saved,Dictionary<string,int> rank,out bool complete)
    {
        // Legacy sessions have no order windows. Never infer missing evidence
        // from timestamps, the SQLite row order or the user's scroll position.
        complete=false;
        var linked=new bool[Math.Max(0,rank.Count-1)];
        using var query=Cmd("SELECT ordinal,ids FROM order_windows WHERE session=$p0 ORDER BY ordinal",saved.Id);
        using var reader=query.ExecuteReader();
        int count=0;
        while(reader.Read())
        {
            if(reader.GetInt32(0)!=++count ||
               JsonSerializer.Deserialize<string[]>(reader.GetString(1)) is not {Length:>1} keys) return false;
            int previous=-1;
            foreach(string key in keys)
            {
                if(!rank.TryGetValue(key,out int position) || position<=previous) return false;
                if(previous>=0 && position==previous+1) linked[previous]=true;
                previous=position;
            }
        }
        complete=!linked.Contains(false);
        return count==saved.OrderWindows;
    }
    internal HashSet<string> KnownKeys(string id, string[] keys)
    {
        using var query = Cmd("SELECT mid FROM records WHERE session=$p0 AND mid IN (SELECT value FROM json_each($p1))", id, JsonSerializer.Serialize(keys));
        using var reader = query.ExecuteReader();
        var result = new HashSet<string>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }
    internal Dictionary<string,(int Role,string Who,bool Event,string Kind,int Photos)> SavedIdentities(string id)
    {
        using var command = Cmd("""
            SELECT r.mid,r.role,r.who,r.event,r.kind,coalesce(a.items,1)
            FROM records r LEFT JOIN albums a ON a.session=r.session AND a.mid=r.mid WHERE r.session=$p0
            """,id);
        using var reader = command.ExecuteReader();
        var result = new Dictionary<string,(int,string,bool,string,int)>();
        while (reader.Read()) result.Add(reader.GetString(0),(reader.GetInt32(1),reader.GetString(2),reader.GetBoolean(3),reader.GetString(4),reader.GetInt32(5)));
        return result;
    }
    public bool AllKnown(string id, string[] keys) => Known(id, keys) == keys.Length;
    public bool AnyKnown(string id, string[] keys) => Known(id, keys) > 0;
    public bool Has(string id, string key)
    {
        using var c = Cmd("SELECT 1 FROM records WHERE session=$p0 AND mid=$p1", id, key);
        return c.ExecuteScalar() != null;
    }
    public IEnumerable<(int Role, string Who, long? Time, string Kind, int Seconds, bool Event)> Records(string id)
    {
        using var c = Cmd("SELECT role,who,stamp,kind,seconds,event FROM records WHERE session=$p0 ORDER BY stamp", id);
        using var r = c.ExecuteReader();
        while (r.Read()) yield return (r.GetInt32(0), r.GetString(1), r.IsDBNull(2) ? null : r.GetInt64(2), r.GetString(3), r.GetInt32(4), r.GetBoolean(5));
    }
    public string? Name(string id, string who) => Cmd("SELECT label FROM names WHERE session=$p0 AND who=$p1", id, who).ExecuteScalar() is byte[] b ? Vault.Open(b) : null;
    public void Dispose() => db.Dispose();
}
