using System.Diagnostics;
namespace FirstChat;

public sealed record ProgressInfo(Checkpoint Session, string Detail, int Batch = 0);
public sealed class Counter(IConversationAdapter adapter, Store store, ScanControl control, Action<ProgressInfo> progress)
{
    public async Task<Checkpoint> Run(Checkpoint start, bool names, CancellationToken ct, bool incremental = false)
    {
        var clock = Stopwatch.StartNew(); var cp = start;
        var thread = start.Thread;
        if (Token.Thread(thread) != thread && thread != "https://fixture.invalid/t/test") throw new InvalidDataException("Invalid route");
        int idle = 0, gaps = 0, stable = 0, waiting = 0, continuous = 0, nudges = 0;
        bool ready = false, seeking = start.Previous.Length > 0 && !incremental;
        string[] before = [], latest = [], anchor = incremental ? start.Latest : start.Previous;
        string signature = "";
        double lastPosition = double.NaN, lastHeight = 0;
        var additions = new List<Item>();
        void Report(Stage s, string detail, int count = 0)
        {
            cp = cp with { State = s.ToString(), Seconds = start.Seconds + (long)clock.Elapsed.TotalSeconds };
            progress(new(cp, detail, count));
        }
        Checkpoint Finish(Stage s, string reason)
        {
            Report(s, reason); if (incremental && s != Stage.COMPLETED) return cp; return store.Save(cp);
        }
        try
        {
            if (incremental && (start.State != "COMPLETED" || anchor.Length == 0 || anchor.Any(k => k[0] != 'I') || start.Ambiguous))
                return Finish(Stage.STALLED, "Update requires stable identifiers and verified history. Recount instead.");
            Report(Stage.INITIALIZING, "Checking thread"); if (!incremental) store.Save(cp);
            while (true)
            {
                await control.Wait(0, ct);
                if (string.IsNullOrEmpty(thread)) return Finish(Stage.WAITING_FOR_CONVERSATION, "Select a conversation");
                Frame f;
                try
                {
                    f = await adapter.ObserveAsync(thread, ct);
                    if (f.Route != thread) return Finish(Stage.WAITING_FOR_CONVERSATION, "Thread changed");
                    if (f.Busy || f.Rows.Length == 0) throw new CoverageException("Waiting for records");
                    waiting = 0;
                }
                catch (Exception e) when (e is TimeoutException or CoverageException or System.Runtime.InteropServices.COMException)
                {
                    if (++waiting > 15) return Finish(Stage.STALLED, "Page unavailable. Reopen the selected chat and resume.");
                    Report(Stage.RECOVERING, "Waiting for a stable transcript");
                    await control.Wait(Math.Min(4000, waiting * 450), ct); continue;
                }
                var rows = f.Rows; var keys = rows.Select(x => x.Key).ToArray();
                if (!ready)
                {
                    if (!f.Bottom) { await adapter.MoveAsync(thread, "latest", ct); stable = 0; }
                    else
                    {
                        var value = Token.Hash(string.Join('|', keys) + f.Height);
                        stable = signature == value ? stable + 1 : 0; signature = value;
                        if (stable >= 2) { ready = true; latest = keys; stable = 0; }
                    }
                    if (!ready)
                    {
                        if (++idle > 60) return Finish(Stage.STALLED, "Latest accessible position could not be established");
                        Report(Stage.LOADING_HISTORY, "Confirming latest position");
                        await control.Wait(control.Interval, ct); continue;
                    }
                    idle = 0;
                }
                // Ignore arrivals beyond the original newest record when still mounted.
                if (before.Length > 0 && before[^1][0] == 'I')
                {
                    int cut = Array.LastIndexOf(keys, before[^1]);
                    if (cut >= 0 && cut + 1 < keys.Length) { rows = rows[..(cut + 1)]; keys = keys[..(cut + 1)]; }
                }
                var match = MessageIdentityEngine.Align(before, keys);
                if (match.Uncertain && !match.Gap) cp = cp with { Ambiguous = true };
                if (match.Gap || incremental && match.Uncertain)
                {
                    if (++gaps > 9) return Finish(Stage.STALLED, "History gap. Saved before the gap.");
                    Report(Stage.RECOVERING, "Rechecking overlap");
                    if (gaps % 2 == 0) await adapter.MoveAsync(thread, "backtrack", ct);
                    await control.Wait(700 * gaps, ct); continue;
                }
                gaps = 0;
                if (incremental || seeking)
                {
                    if (keys.Any(k => k[0] != 'I') || anchor.Length == 0 || anchor[0][0] != 'I') return Finish(Stage.STALLED, "No stable recovery anchor. Use full recount.");
                    var point = incremental ? anchor[^1] : anchor[0];
                    int at = Array.IndexOf(keys, point);
                    if (incremental)
                    {
                        var part = at < 0 ? rows[..match.Take] : rows[(at + 1)..Math.Max(at + 1, match.Take)];
                        additions.AddRange(part);
                        if (additions.Count > 50000) return Finish(Stage.STALLED, "Large update. Use a full recount.");
                    }
                    if (at >= 0)
                    {
                        var savedSegment = incremental ? anchor.TakeLast(Math.Min(3, anchor.Length)).ToArray() : anchor.Take(3).ToArray();
                        int from = incremental ? at - savedSegment.Length + 1 : at;
                        if (from < 0 || !keys.Skip(from).Take(savedSegment.Length).SequenceEqual(savedSegment) || !store.Has(cp.Id, point)) return Finish(Stage.STALLED, "Boundary mismatch. Use full recount.");
                        if (incremental)
                        {
                            cp = store.Commit(cp with { Latest = latest, State = "COMPLETED" }, additions, cp.Previous, names, ct);
                            return Finish(Stage.COMPLETED, "New records added. Older edits and deletions were not rechecked.");
                        }
                        seeking = false;
                        cp = store.Commit(cp, rows[..at], keys, names, ct);
                    }
                    else Report(Stage.RECOVERING, "Seeking saved boundary without adding records");
                }
                else if (match.Take > 0)
                {
                    cp = store.Commit(cp with { Latest = cp.Latest.Length == 0 ? latest : cp.Latest, Ambiguous = cp.Ambiguous || match.Uncertain }, rows[..match.Take], keys, names, ct);
                    Report(Stage.PROCESSING_MESSAGES, "Saved overlapping batch", match.Take);
                }
                bool moved = lastPosition != f.Position || lastHeight != f.Height || match.Take > 0;
                idle = moved ? 0 : idle + 1;
                if (lastHeight != f.Height || match.Take > 0) continuous = 0; else if (++continuous > 160 && Math.Abs(f.Position - lastPosition) < 1) return Finish(Stage.STALLED, "No new history evidence");
                lastHeight = f.Height; lastPosition = f.Position;
                before = keys;
                stable = f.Top && f.Evidence && !moved ? stable + 1 : 0;
                if (stable >= 5)
                {
                    if (seeking || incremental) return Finish(Stage.STALLED, "Boundary not found. Use full recount.");
                    if (cp.Total == 0 || cp.Ambiguous || !cp.Balanced) return Finish(Stage.PARTIALLY_COMPLETED, "Boundary reached with uncertain identities.");
                    return Finish(Stage.COMPLETED, "Accessible boundary verified. Unavailable history remains outside coverage.");
                }
                if (match.Take > 0) nudges = 0;
                if (f.Top && !f.Evidence && idle >= 5 && nudges < 3)
                {
                    // Re-enter the loading threshold after delayed layout changes.
                    nudges++;
                    await adapter.MoveAsync(thread, "backtrack", ct);
                    await control.Wait(450 * nudges, ct);
                    await adapter.MoveAsync(thread, "older", ct);
                    idle = 0;
                }
                if (idle >= 18) return Finish(Stage.STALLED, "Earlier history unverified. Check network or secure storage.");
                if (!f.Top && match.Take == 0) await adapter.MoveAsync(thread, "older", ct);
                Report(Stage.LOADING_HISTORY, f.Top ? "Verifying beginning" : "Reading older history");
                await control.Wait(Math.Min(3500, control.Interval + idle * 180), ct);
            }
        }
        catch (OperationCanceledException) { return Finish(Stage.CANCELLED, "Stopped and saved"); }
        catch (CoverageException) { return Finish(Stage.STALLED, "Thread or layout changed"); }
        catch (Exception) { return Finish(Stage.FAILED, "Interrupted. Reopen the thread and verify the saved boundary."); }
    }
}
