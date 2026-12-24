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
        string? pendingRepair = null;
        bool inSaved = false;
        var priorRoles = new Dictionary<string, (int Role, bool Event, string Kind)>();
        string? roleMismatch = null;
        int mismatchReads = 0, conflictBudget = 0;
        string? snapshotTip = null;
        int knownSkips = 0;
        int seekRetry = 0;
        bool nearAnchor = false;
        string[]? unresolved = null;
        bool triedHint = false;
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
                    cp = cp with { SeenAgain = cp.SeenAgain + visible.Length - groups.Length };
                    f = f with { Rows = groups.Select(g => g.First()).ToArray() };
                    waiting = 0;
                }
                catch (Exception e) when (e is TimeoutException or CoverageException or System.Runtime.InteropServices.COMException)
                {
                    pendingRepair = null;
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
                        if (tip < 0)
                        {
                            // On resume this is only a navigation snapshot. The
                            // original saved cutoff and counter must remain fixed.
                            if (!seeking || ++idle > 60) return Finish(Stage.STALLED, "Initial message no longer visible.");
                            snapshotTip = null;
                            signature = "";
                            stable = 0;
                            Report(Stage.RECOVERING, "Waiting for the original conversation to render");
                            await control.Wait(control.Interval, ct);
                            continue;
                        }
                        keys = keys[..(tip + 1)];
                        rows = rows[..(tip + 1)];
                        var value = Token.Hash(string.Join('|', rows.Select(x => x.Key + x.Role + x.Kind)));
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
                // Same ID can resolve to a call card after text has rendered.
                // Do not certify a total when the counted role/event classification changed.
                if (!incremental && !seeking && priorRoles.Count > 0)
                {
                    var conflict = Array.FindIndex(rows, x => priorRoles.TryGetValue(x.Key, out var prior) &&
                        (prior.Role != x.Role || prior.Event != x.Event || (prior.Kind != "voice" && x.Kind == "voice")));
                    if (conflict >= 0)
                    {
                        var row = rows[conflict];
                        var prior = priorRoles[row.Key];
                        // A virtualized player can disappear and remount after resume.
                        // Reuse an exact persisted role/event/voice match without writing twice.
                        if (row.Stable && row.Role != 0 && prior.Role == row.Role && !prior.Event &&
                            row.Kind == "voice" && store.Disagreement(cp.Id, row, false) == null)
                        {
                            priorRoles[row.Key] = (row.Role, false, "voice");
                            roleMismatch = null;
                            conflictBudget = 0;
                            continue;
                        }
                        string proof = row.Key + row.Role + row.Kind;
                        if (++conflictBudget > 12) return Finish(Stage.STALLED, "Unstable message evidence");
                        if (roleMismatch != proof) mismatchReads = 0;
                        roleMismatch = proof;
                        if (++mismatchReads >= 3)
                        {
                            if (row.Kind == "voice" && prior.Role == row.Role && !prior.Event &&
                                store.ConfirmVoice(cp, row) is { } fixedVoice)
                            {
                                // A persisted promotion resolves one distinct ID. Limit consecutive
                                // inconclusive reads, even when several players mount together.
                                conflictBudget = 0;
                                cp = fixedVoice;
                                priorRoles[row.Key] = (row.Role, false, "voice");
                                roleMismatch = null;
                                continue;
                            }
                            string reason = prior.Role != row.Role ? "Changed sender role" :
                                prior.Event != row.Event ? "Changed message/event classification" : "Conflicting media type";
                            return Finish(Stage.STALLED, reason + ". Saved the last count for review.");
                        }
                        stable = 0;
                        Report(Stage.RECOVERING, "Rechecking delayed sender or player");
                        await control.Wait(Math.Max(600, control.Interval), ct);
                        continue;
                    }
                    roleMismatch = null;
                    conflictBudget = 0;
                }
                var match = MessageIdentityEngine.Align(before, keys);
                if (!incremental && !seeking && match.Gap &&
                    MessageIdentityEngine.Insertions(before, keys) is { } inserted)
                {
                    var proof = Token.Hash(string.Join('|', rows.Select(x => x.Key + x.Role + x.Kind)));
                    stable = 0;
                    if (pendingRepair != proof)
                    {
                        if (++gaps > 6) return Finish(Stage.STALLED, "Changing message order");
                        pendingRepair = proof;
                        Report(Stage.RECOVERING, "Confirming late messages");
                        await control.Wait(control.Interval, ct);
                        continue;
                    }
                    if (inserted.Any(i => store.Has(cp.Id, keys[i])))
                        return Finish(Stage.STALLED, "Reordered message");
                    var tip = cp.Latest;
                    var offset = Array.IndexOf(tip, before[0]);
                    if (offset >= 0 && tip.Skip(offset).Take(before.Length).SequenceEqual(before))
                        tip = [.. tip.Take(offset), .. keys, .. tip.Skip(offset + before.Length)];
                    cp = store.Commit(cp with { Recovered = cp.Recovered + inserted.Length },
                        inserted.Select(i => rows[i]).ToArray(), keys, names, ct, tip);
                    priorRoles = rows.ToDictionary(x => x.Key, x => (x.Role, x.Event, x.Kind));
                    before = keys;
                    pendingRepair = null;
                    gaps = idle = 0;
                    continue;
                }
                pendingRepair = null;
                // Virtualization can replace a complete viewport on a recovery walk.
                // It is safe to navigate across verified IDs without advancing the
                // committed edge. Only the original ordered anchor can resume writes.
                if (match.Gap && seeking && cp.Previous.Length > 0 && keys.Length >= 2)
                {
                    int edge = Array.IndexOf(keys, cp.Previous[0]);
                    if (unresolved == null && edge < 0 && store.AllKnown(cp.Id, keys) && ++knownSkips <= 64)
                    {
                        seeking = inSaved = true;
                        anchor = cp.Previous;
                        before = keys;
                        stable = gaps = 0;
                        Report(Stage.RECOVERING, "Crossing previously verified messages");
                        if (!f.Top) await adapter.MoveAsync(thread, nearAnchor && adapter is IPositionHint ? "careful" : "older", ct);
                        await control.Wait(control.Interval, ct);
                        continue;
                    }
                    if (seeking && edge >= 0 && keys.Length - edge >= Math.Min(3, anchor.Length) &&
                        keys.Skip(edge).Take(Math.Min(3, anchor.Length)).SequenceEqual(anchor.Take(3)))
                    {
                        // Require the full saved-segment checks below as on a fresh resume.
                        match = MessageIdentityEngine.Align([], keys);
                    }
                }
                if (match.Gap || match.Uncertain)
                {
                    stable = 0;
                    if (gaps == 0) cp = cp with { Gaps = cp.Gaps + 1 };
                    // A pixel position is only a hint. Never count from it without
                    // the next frame passing the same ordered overlap check.
                    if (!triedHint && !seeking && !incremental && lastHeight > 0 && adapter is IPositionHint hint)
                    {
                        triedHint = true;
                        if (await hint.Restore(thread, lastPosition, lastHeight, ct))
                        {
                            Report(Stage.RECOVERING, "Checking the last visible position");
                            await control.Wait(control.Interval, ct);
                            continue;
                        }
                    }
                    if (++gaps > 3)
                    {
                        if (incremental || cp.Previous.Length == 0 || ++restarts > 2)
                            return Finish(Stage.STALLED, "History gap. Last verified count preserved.");
                        ready = false;
                        seeking = true;
                        inSaved = false;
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
                    if (seeking)
                    {
                        int newest = Array.IndexOf(keys, cp.Latest.LastOrDefault() ?? "");
                        int high = newest >= 0 ? newest : keys.Length - 1;
                        int low = Math.Max(0, at);
                        if (!nearAnchor && cp.Anchors != null)
                        {
                            var visibleKeys = keys.ToHashSet();
                            nearAnchor = cp.Anchors.Any(h => h.Length >= 2 && h.All(visibleKeys.Contains));
                        }
                        if (!inSaved && newest < 0)
                        {
                            foreach (var checkpoint in cp.Anchors ?? [])
                            {
                                int pos = Array.IndexOf(keys, checkpoint[0]);
                                if (pos >= 0 && keys.Skip(pos).Take(checkpoint.Length).SequenceEqual(checkpoint))
                                { high = pos + checkpoint.Length - 1; inSaved = true; break; }
                            }
                        }
                        inSaved |= newest >= 0;
                        if (inSaved && (low > high || !store.AllKnown(cp.Id, keys[low..(high + 1)])))
                        {
                            // An older page may have displaced the anchor before the
                            // viewport settled. Retain every unseen key until proven.
                            if (at >= 0 || ++seekRetry > 4) return Finish(Stage.STALLED, "Unverified message inside saved history");
                            unresolved = (unresolved ?? []).Concat(keys.Where(k => !store.Has(cp.Id, k))).Distinct().ToArray();
                            Report(Stage.RECOVERING, "Reacquiring displaced edge");
                            if (seekRetry >= 2) await adapter.MoveAsync(thread, "backtrack", ct);
                            await control.Wait(control.Interval + 350, ct);
                            continue;
                        }
                        if (unresolved != null)
                        {
                            if (at < 0 && ++seekRetry <= 6 && !f.Top)
                            {
                                Report(Stage.RECOVERING, "Approaching the saved edge in small steps");
                                await adapter.MoveAsync(thread, "careful", ct);
                                await control.Wait(control.Interval, ct);
                                continue;
                            }
                            if (at < 0 || !unresolved.All(k => keys.Take(at).Contains(k)))
                                return Finish(Stage.STALLED, "Unresolved history gap");
                            unresolved = null;
                            seekRetry = 0;
                        }
                    }
                    if (incremental)
                    {
                        var part = at < 0 ? rows[..match.Take] : rows[(at + 1)..Math.Max(at + 1, match.Take)];
                        additions.AddRange(part);
                        if (additions.Count > 50000) return Finish(Stage.STALLED, "Large update. Use a full recount.");
                    }
                    if (at >= 0 && (!incremental || at + 1 >= Math.Min(3, anchor.Length)))
                    {
                        var savedSegment = incremental ? anchor.TakeLast(Math.Min(3, anchor.Length)).ToArray() : anchor.Take(Math.Min(anchor.Length, keys.Length - at)).ToArray();
                        int from = incremental ? at - savedSegment.Length + 1 : at;
                        if (savedSegment.Length < Math.Min(2, anchor.Length) || from < 0 || !keys.Skip(from).Take(savedSegment.Length).SequenceEqual(savedSegment) || !store.AllKnown(cp.Id, savedSegment)) return Finish(Stage.STALLED, "Boundary mismatch. Use full recount.");
                        var changed = rows.Skip(from).Take(savedSegment.Length)
                            .Select(x => (Row: x, Reason: store.Disagreement(cp.Id, x, cp.Mode == "Hybrid")))
                            .FirstOrDefault(x => x.Reason != null);
                        if (changed.Reason != null)
                        {
                            string fingerprint = changed.Row.Key + changed.Reason + changed.Row.Role + changed.Row.Kind;
                            if (roleMismatch != fingerprint) mismatchReads = 0;
                            roleMismatch = fingerprint;
                            if (!incremental && ++conflictBudget <= 12 && ++mismatchReads < 3)
                            {
                                Report(Stage.RECOVERING, "Verifying saved " + changed.Reason);
                                await control.Wait(Math.Max(control.Interval, 600), ct);
                                continue;
                            }
                            if (!incremental && mismatchReads >= 3 && changed.Reason == "voice classification" &&
                               store.ConfirmVoice(cp, changed.Row) is { } corrected)
                            {
                                conflictBudget = 0;
                                cp = corrected;
                                roleMismatch = null;
                                continue;
                            }
                            return Finish(Stage.STALLED, "Review required: " + changed.Reason);
                        }
                        roleMismatch = null;
                        conflictBudget = 0;
                        if (incremental)
                        {
                            if (store.AnyKnown(cp.Id, additions.Select(x => x.Key).ToArray()))
                                return Finish(Stage.STALLED, "Unexpected old message after the update boundary.");
                            cp = store.Commit(cp with { State = "COMPLETED" }, additions, cp.Previous, names, ct, latest);
                            return Finish(Stage.COMPLETED, "New records added. Older edits and deletions were not rechecked.");
                        }
                        if (store.AnyKnown(cp.Id, keys[..at]))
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
                    if (store.AnyKnown(cp.Id, keys[..match.Take]))
                        return Finish(Stage.STALLED, "Repeated history before the boundary.");
                    cp = store.Commit(cp, rows[..match.Take], keys, names, ct, cp.Latest.Length == 0 ? latest : null);
                    // Limit retries per saved edge, not per multi-hour conversation.
                    knownSkips = restarts = 0;
                    Report(Stage.PROCESSING_MESSAGES, "Saved overlapping batch", match.Take);
                }
                bool moved = lastPosition != f.Position || lastHeight != f.Height || match.Take > 0;
                idle = moved ? 0 : idle + 1;
                if (match.Take > 0) continuous = 0; else if (++continuous > 160) return Finish(Stage.STALLED, "No new history evidence");
                lastHeight = f.Height; lastPosition = f.Position;
                if (match.Take > 0)
                {
                    before = keys;
                    if (!seeking && !incremental) priorRoles = rows.Take(keys.Length).ToDictionary(x => x.Key, x => (x.Role, x.Event, x.Kind));
                }
                stable = f.Top && f.Evidence && !moved ? stable + 1 : 0;
                if (stable >= 5)
                {
                    if (seeking || incremental) return Finish(Stage.STALLED, "Boundary not found. Use full recount.");
                    if (cp.Total == 0 || cp.Ambiguous || !cp.Balanced) return Finish(Stage.PARTIALLY_COMPLETED, "Boundary reached with uncertain identities.");
                    return Finish(Stage.COMPLETED, "Accessible boundary verified. Unavailable history remains outside coverage.");
                }
                if (match.Take > 0) { nudges = 0; triedHint = false; }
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
                if (!f.Top && match.Take == 0) await adapter.MoveAsync(thread, seeking && nearAnchor && adapter is IPositionHint ? "careful" : "older", ct);
                Report(Stage.LOADING_HISTORY, f.Top ? "Verifying beginning" : "Reading older history");
                if (!f.Top && idle <= 1 && control.Settle != null)
                    await control.Settle(control.Interval, ct);
                else await control.Wait(Math.Min(3500, control.Interval + idle * 180), ct);
            }
        }
        catch (OperationCanceledException) { return Finish(Stage.CANCELLED, "Stopped and saved"); }
        catch (CoverageException) { return Finish(Stage.STALLED, "Thread or layout changed"); }
        catch (Exception) { return Finish(Stage.FAILED, "Interrupted. Reopen the thread and verify the saved boundary."); }
    }
}
