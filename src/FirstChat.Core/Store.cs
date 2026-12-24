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
public sealed class Store : IDisposable
{
    readonly SqliteConnection db;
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
 CREATE TABLE IF NOT EXISTS settings(k TEXT PRIMARY KEY,data BLOB);
 PRAGMA user_version=1;
 """);
        if ((string?)Cmd("PRAGMA quick_check(1)").ExecuteScalar() != "ok") throw new InvalidDataException("Database integrity");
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
        using var c = Cmd("SELECT data FROM sessions ORDER BY updated DESC,rowid DESC LIMIT 200"); using var r = c.ExecuteReader();
        List<Checkpoint> rows = []; while (r.Read()) rows.Add(JsonSerializer.Deserialize<Checkpoint>(Vault.Open((byte[])r[0]))!); return rows;
    }
    static void CheckProgress(Checkpoint? prior, Checkpoint next)
    {
        if (prior != null && (prior.Thread != next.Thread || prior.Total != next.Total ||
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
        a = a with { Updated = DateTimeOffset.UtcNow.ToUnixTimeSeconds() };
        Exec("INSERT INTO sessions VALUES($p0,$p1,$p2,$p3,$p4) ON CONFLICT(id) DO UPDATE SET state=excluded.state,updated=excluded.updated,data=excluded.data", a.Id, Token.Hash(a.Thread), a.Updated, a.State, Vault.Seal(JsonSerializer.Serialize(a)));
        return a;
    }
    public Checkpoint Commit(Checkpoint a, IReadOnlyList<Item> batch, string[] boundary, bool names = false, CancellationToken ct = default, string[]? latest = null)
    {
        using var tx = db.BeginTransaction();
        active = tx; var prior = Read(a.Id);
        CheckProgress(prior, a);
        if (latest != null) a = a with { Latest = latest };
        if (prior == null) Write(a);
        using var insert = Cmd("INSERT OR IGNORE INTO records VALUES($p0,$p1,$p2,$p3,$p4,$p5,$p6,$p7)", a.Id, "", 0, "", 0L, "", 0, 0);
        insert.Transaction = tx; insert.Prepare();
        long mine = a.Mine, other = a.Other, unknown = a.Unknown, duplicates = a.Duplicates; bool uncertain = a.Ambiguous;
        long? oldest = a.Oldest, newest = a.Newest; var people = new Dictionary<string, string>();
        foreach (var row in batch)
        {
            ct.ThrowIfCancellationRequested(); row.Validate();
            string who = row.Role switch { 0 => "unknown", 1 => "self", _ => row.Sender! };
            if (!people.TryGetValue(who, out string? hash))
            {
                hash = Token.Hash(a.Id + ":" + who); people[who] = hash;
                if (names && row.Role == 2) Exec("INSERT OR IGNORE INTO names VALUES($p0,$p1,$p2)", a.Id, hash, Vault.Seal(who));
            }
            if (!row.Stable) uncertain = true;
            var p = insert.Parameters;
            p[1].Value = row.Stable ? row.Key : Guid.NewGuid().ToString("N"); p[2].Value = row.Role; p[3].Value = hash;
            p[4].Value = row.Time is long t ? t : DBNull.Value; p[5].Value = row.Kind; p[6].Value = row.Seconds; p[7].Value = row.Event ? 1 : 0;
            if (insert.ExecuteNonQuery() == 0) { duplicates++; continue; }
            if (row.Event) continue;
            if (row.Time is long ts) { oldest = Math.Min(oldest ?? ts, ts); newest = Math.Max(newest ?? ts, ts); }
            switch (row.Role) { case 1: mine++; break; case 2: other++; break; default: unknown++; break; }
        }
        var next = Write(a with { Total = mine + other + unknown, Oldest = oldest, Newest = newest, LastProgress = mine + other + unknown > a.Total ? DateTimeOffset.UtcNow.ToUnixTimeSeconds() : a.LastProgress, Mine = mine, Other = other, Unknown = unknown, Duplicates = duplicates, Previous = boundary, Ambiguous = uncertain });
        ct.ThrowIfCancellationRequested(); tx.Commit(); return next;
    }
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
