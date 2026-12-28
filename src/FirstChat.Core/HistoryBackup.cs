namespace FirstChat;

public sealed partial class Store
{
    // Create a separate history database. Settings, the selected thread and
    // the browser profile never enter the copy. DPAPI fields remain sealed.
    public int BackupHistory(string file)
    {
        string full = Path.GetFullPath(file);
        if (File.Exists(full)) throw new IOException("Choose a new backup filename.");
        string draft = full + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            int count;
            using (var copy = new Store(draft))
            {
                count = copy.RestoreHistory(db.DataSource);
                copy.Exec("PRAGMA wal_checkpoint(TRUNCATE)");
                copy.Exec("PRAGMA journal_mode=DELETE");
            }
            File.Move(draft,full);
            return count;
        }
        finally { if (File.Exists(draft)) File.Delete(draft); }
    }

    // Skip matching sessions instead of replacing progress. Validate all new
    // checkpoints with the current Windows account before committing the merge.
    public int RestoreHistory(string file)
    {
        var path = Path.GetFullPath(file);
        if (!File.Exists(path) || StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(db.DataSource),path))
            throw new IOException("Select a different history backup");
        Exec("ATTACH DATABASE $p0 AS source", path);
        try
        {
            using var version = Cmd("PRAGMA source.user_version");
            if (Convert.ToInt32(version.ExecuteScalar()) != 1) throw new InvalidDataException("Unsupported backup format");
            using var check = Cmd("PRAGMA source.quick_check(1)");
            if ((string?)check.ExecuteScalar() != "ok") throw new InvalidDataException("Damaged history");
            using var tx = db.BeginTransaction(deferred:true);
            active = tx;
            Exec("CREATE TEMP TABLE restoring(id TEXT PRIMARY KEY)");
            Exec("""
                INSERT INTO restoring SELECT id FROM source.sessions
                WHERE state <> 'VERIFYING' AND NOT EXISTS
                (SELECT 1 FROM main.sessions m WHERE m.id=source.sessions.id)
                """);
            var ids = new List<string>();
            using (var list = Cmd("SELECT id FROM restoring"))
            using (var rows = list.ExecuteReader())
                while (rows.Read()) ids.Add(rows.GetString(0));
            Exec("""
                INSERT INTO main.sessions SELECT * FROM source.sessions WHERE id IN (SELECT id FROM restoring);
                INSERT INTO main.records SELECT * FROM source.records WHERE session IN (SELECT id FROM restoring);
                INSERT INTO main.names SELECT * FROM source.names WHERE session IN (SELECT id FROM restoring);
                INSERT INTO main.journal SELECT * FROM source.journal WHERE session IN (SELECT id FROM restoring);
                """);
            using (var albums = Cmd("SELECT 1 FROM source.sqlite_master WHERE type='table' AND name='albums'"))
                if (albums.ExecuteScalar() != null)
                    Exec("INSERT INTO main.albums SELECT session,mid,items FROM source.albums WHERE session IN (SELECT id FROM restoring)");
            using (var windows = Cmd("SELECT 1 FROM source.sqlite_master WHERE type='table' AND name='order_windows'"))
                if (windows.ExecuteScalar() != null)
                    Exec("INSERT INTO main.order_windows SELECT session,ordinal,ids FROM source.order_windows WHERE session IN (SELECT id FROM restoring)");
            foreach (var id in ids)
            {
                var saved = Read(id);
                if (saved == null || saved.Id != id || !saved.Balanced || !MatchesTotals(saved) || !HasOrderWindows(saved))
                    throw new InvalidDataException("Backup does not match its records");
            }
            Exec("DROP TABLE restoring");
            tx.Commit();
            return ids.Count;
        }
        finally { Exec("DETACH DATABASE source"); }
    }
}
