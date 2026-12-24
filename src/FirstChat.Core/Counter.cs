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
        int restarts = 0, idle = 0, gaps = 0, stable = 0, waiting = 0, continuous = 0, nudges = 0;
        bool ready = false, seeking = start.Previous.Length > 0 && !incremental;
        string[] before = [], latest = [], anchor = incremental ? start.Latest : start.Previous;
        string signature = "";
        string? snapshotTip = null;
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
            if (start.Total > 0 && !incremental && !seeking)
                return Finish(Stage.STALLED, "Missing checkpoint. Use a separate full recount.");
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
                    if (f.CallActive)
                    {
                        stable = 0;
                        Report(Stage.RECOVERING, "Call in progress. Waiting without counting.");
                        await control.Wait(2000, ct);
                        continue;
                    }
                    if (f.Busy || f.Rows.Length == 0) throw new CoverageException("Waiting for records");
                    // Transient unkeyed call banners must never become anchors.
                    var visible = f.Rows.Where(x => !x.Event || x.Stable).ToArray();
                    if (visible.Length == 0 || visible.Any(x => !x.Stable))
                        throw new CoverageException("Waiting for stable message IDs");
                    var groups = visible.GroupBy(x => x.Id, StringComparer.Ordinal).ToArray();
                    if (groups.Any(g => g.Any(x => x.Role != g.First().Role || x.Event != g.First().Event)))
                        throw new CoverageException("Conflicting sender or event");
                    f = f with { Rows = groups.Select(g => g.First()).ToArray() };
                    waiting = 0;
                }
                catch (Exception e) when (e is TimeoutException or CoverageException or System.Runtime.InteropServices.COMException)
                {
                    stable = 0;
                    if (++waiting > 15) return Finish(Stage.STALLED, "Page unavailable. Reopen the selected chat and resume.");
                    Report(Stage.RECOVERING, "Waiting for a stable transcript");
                    await control.Wait(Math.Min(4000, waiting * 450), ct); continue;
                }
                if (control.Paused) continue;
                var rows = f.Rows; var keys = rows.Select(x => x.Key).ToArray();
                if (!ready)
                {
                    if (!f.Bottom) { await adapter.MoveAsync(thread, "latest", ct); stable = 0; }
                    else
                    {
                        // Freeze at the first reliable bottom even if the chat keeps receiving messages.
                        snapshotTip ??= keys[^1];
                        int tip = Array.IndexOf(keys, snapshotTip);
                        if (tip < 0) return Finish(Stage.STALLED, "Initial message no longer visible.");
                        keys = keys[..(tip + 1)];
                        rows = rows[..(tip + 1)];
                        var value = Token.Hash(string.Join('|', keys));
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
                if (match.Gap || match.Uncertain)
                {
                    stable = 0;
                    if (++gaps > 3)
                    {
                        if (incremental || cp.Previous.Length == 0 || ++restarts > 2)
                            return Finish(Stage.STALLED, "History gap. Last verified count preserved.");
                        ready = false;
                        seeking = true;
                        before = [];
                        anchor = cp.Previous;
                        signature = "";
                        snapshotTip = null;
                        idle = gaps = continuous = nudges = 0;
                        Report(Stage.RECOVERING, "Finding the saved boundary. Count frozen.");
                        await adapter.MoveAsync(thread, "latest", ct);
                    }
                    else
                    {
                        Report(Stage.RECOVERING, "Rechecking overlap");
                        if (gaps == 2) await adapter.MoveAsync(thread, "backtrack", ct);
                    }
                    await control.Wait(700 * Math.Max(1, gaps), ct); continue;
                }
                gaps = 0;
                if (incremental || seeking)
                {
                    if (keys.Any(k => k[0] != 'I') || anchor.Length == 0 || anchor[0][0] != 'I') return Finish(Stage.STALLED, "No stable recovery anchor. Use full recount.");
                    var point = incremental ? anchor[^1] : anchor[0];
                    int at = Array.IndexOf(keys, point);
                    // When the update edge first appears at the top of a window,
                    // collect only newer rows and wait for its older neighbours.
                    if (incremental)
                    {
                        var part = at < 0 ? rows[..match.Take] : rows[(at + 1)..Math.Max(at + 1, match.Take)];
                        additions.AddRange(part);
                        if (additions.Count > 50000) return Finish(Stage.STALLED, "Large update. Use a full recount.");
                    }
                    if (at >= 0 && (!incremental || at + 1 >= Math.Min(3, anchor.Length)))
                    {
                        var savedSegment = incremental ? anchor.TakeLast(Math.Min(3, anchor.Length)).ToArray() : anchor.Take(3).ToArray();
                        int from = incremental ? at - savedSegment.Length + 1 : at;
                        if (from < 0 || !keys.Skip(from).Take(savedSegment.Length).SequenceEqual(savedSegment) || savedSegment.Any(key => !store.Has(cp.Id, key))) return Finish(Stage.STALLED, "Boundary mismatch. Use full recount.");
                        if (incremental)
                        {
                            if (additions.Any(x => store.Has(cp.Id, x.Key)))
                                return Finish(Stage.STALLED, "Unexpected old message after the update boundary.");
                            cp = store.Commit(cp with { State = "COMPLETED" }, additions, cp.Previous, names, ct, latest);
                            return Finish(Stage.COMPLETED, "New records added. Older edits and deletions were not rechecked.");
                        }
                        if (keys.Take(at).Any(k => store.Has(cp.Id, k)))
                            return Finish(Stage.STALLED, "Reordered history. Saved count preserved.");
                        seeking = false;
                        // Only saved records can be used as future recovery anchors.
                        keys = keys[..(at + savedSegment.Length)];
                        cp = store.Commit(cp, rows[..at], keys, names, ct);
                        if (at > 0) restarts = 0;
                    }
                    else Report(Stage.RECOVERING, "Seeking saved boundary without adding records");
                }
                else if (match.Take > 0)
                {
                    if (keys.Take(match.Take).Any(k => store.Has(cp.Id, k)))
                        return Finish(Stage.STALLED, "Repeated history before the boundary.");
                    cp = store.Commit(cp, rows[..match.Take], keys, names, ct, cp.Latest.Length == 0 ? latest : null);
                    // Limit retries per saved edge, not per multi-hour conversation.
                    restarts = 0;
                    Report(Stage.PROCESSING_MESSAGES, "Saved overlapping batch", match.Take);
                }
                bool moved = lastPosition != f.Position || lastHeight != f.Height || match.Take > 0;
                idle = moved ? 0 : idle + 1;
                if (match.Take > 0) continuous = 0; else if (++continuous > 160) return Finish(Stage.STALLED, "No new history evidence");
                lastHeight = f.Height; lastPosition = f.Position;
                if (match.Take > 0) before = keys;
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
