using System.Diagnostics;
namespace FirstChat;

public sealed record ProgressInfo(Checkpoint Session, string Detail, int Batch = 0);
public sealed class Counter(IConversationAdapter adapter, Store store, ScanControl control, Action<ProgressInfo> progress)
{
    public async Task<Checkpoint> Run(Checkpoint start, bool names, CancellationToken ct, bool incremental = false)
    {
        control.ObserveClean(false);
        var clock = Stopwatch.StartNew(); var cp = start;
        var thread = start.Thread;
        if (Token.Thread(thread) != thread && thread != "https://fixture.invalid/t/test") throw new InvalidDataException("Invalid route");
        int restarts = 0, idle = 0, gaps = 0, stable = 0, waiting = 0, continuous = 0, nudges = 0;
        bool ready = false, seeking = start.Previous.Length > 0 && !incremental;
        string[] before = [], latest = [], anchor = incremental ? start.Latest : start.Previous;
        string signature = "";
        string? pendingRepair = null;
        int pendingReads = 0;
        var startup = new HashSet<string>();
        int localTries = 0;
        static string Evidence(Item[] items) => Token.Hash(string.Join('|', items.Select(x => x.Key + x.Role + x.Kind + x.PhotoCount)));
        bool inSaved = false;
        var priorRoles = new Dictionary<string, (int Role, bool Event, string Kind, string? Sender)>();
        string? roleMismatch = null;
        int mismatchReads = 0, conflictBudget = 0;
        string? snapshotTip = seeking || incremental ? null : start.StartTip;
        string? renderedProof = null;
        int renderAttempts = 0;
        string[] confirmed = [];
        Checkpoint SaveEvidence(Checkpoint updated) => incremental ? updated : store.Save(updated);
        async Task<bool> WaitForRender()
        {
            stable = 0;
            roleMismatch = pendingRepair = null;
            if (++renderAttempts > 20) return false;
            Report(Stage.RECOVERING, "Waiting for missing message rows");
            await control.Wait(Math.Min(1200, 150 * renderAttempts), ct);
            return true;
        }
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
            if (s == Stage.COMPLETED && (cp.Awaiting != 0 || !cp.Balanced || !store.MatchesTotals(cp)))
            {
                s = Stage.STALLED;
                reason = "Unresolved IDs or totals. Review the saved count.";
            }
            Report(s, reason); if (incremental && s != Stage.COMPLETED) return cp; return store.Save(cp);
        }
        try
        {
            if (start.Total > 0 && !incremental && !seeking)
                return Finish(Stage.STALLED, "Missing checkpoint. Use a separate full recount.");
            if (incremental && (start.Awaiting > 0 || start.State != "COMPLETED" || anchor.Length == 0 || anchor.Any(k => k[0] != 'I') || start.Ambiguous))
                return Finish(Stage.STALLED, "Update requires stable identifiers and verified history. Recount instead.");
            bool review = seeking && start.Mode is ("Count" or "Scroll") && start.Latest.Length>0 &&
                (start.Review != null || start.State=="STALLED" && start.Awaiting==0);
            if (review) cp = cp with { Review = start.Review ?? [] };
            Report(Stage.INITIALIZING, "Checking thread"); if (!incremental) cp = store.Save(cp);
            if (review)
            {
                // Re-read into a separate, disposable store. During verification
                // the visible total remains the original durable count.
                var interval = new SavedRange(adapter,store,cp,control);
                var verified = await interval.Verify(ct,(seen,required,unseen) =>
                {
                    if (!cp.Review!.SequenceEqual(unseen)) cp = store.Save(cp with { Review = unseen });
                    Report(Stage.RECOVERING,$"Rechecking saved range {seen}/{required}");
                });
                if (verified == null)
                {
#if FIELDTEST
                    if (interval.Detail.Length!=0) Report(Stage.RECOVERING,"Review stopped: "+interval.Detail);
#endif
                    return Finish(Stage.STALLED,interval.Failure);
                }
                cp = store.Commit(cp with { Review=null, Recovered=cp.Recovered+verified.Additions.Length },
                    verified.Additions,verified.Edge,names,ct,verified.Tip);
                anchor = cp.Previous;
                ready = true;
                Report(Stage.RECOVERING,"Saved range verified. Checking the original edge.");
            }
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
                        renderedProof = null;
                        roleMismatch = pendingRepair = null;
                        stable = 0;
                        Report(Stage.RECOVERING, "Call in progress. Waiting without counting.");
                        await control.Wait(2000, ct);
                        continue;
                    }
                    if (f.Lost) return Finish(Stage.STALLED, "Page changed too quickly. Check the last saved boundary.");
                    // A removal between two observations may precede the first
                    // commit of this window. The insertion repair below handles
                    // neighbours that are already part of the saved boundary.
                    if (f.Transient is { Length: > 0 })
                    {
                        var slots = new List<RenderGap>(f.Gaps ?? []);
                        var mounted = f.Rows.Select(row=>row.Id).ToArray();
                        foreach (var trio in f.Transient)
                        {
                            if (trio.Length != 3 || trio.Any(string.IsNullOrEmpty))
                                return Finish(Stage.STALLED, "Malformed change evidence");
                            int left = Array.IndexOf(mounted,trio[0]);
                            if (left < 0 || left+1 >= mounted.Length || mounted[left+1]!=trio[2] ||
                                mounted.Contains(trio[1]) || store.Has(cp.Id,"I"+Token.Hash(trio[1]))) continue;
                            int old = Array.IndexOf(before,"I"+Token.Hash(trio[0]));
                            if (!seeking && !incremental && cp.Pending == null && old>=0 && old+1<before.Length &&
                                before[old+1]=="I"+Token.Hash(trio[2])) continue;
                            slots.Add(new(trio[0],trio[1],trio[2]));
                        }
                        if (slots.Count>0) f=f with { Gaps=slots.ToArray() };
                    }
                    if (f.Gaps is { Length: > 0 })
                    {
                        renderedProof = null;
                        confirmed = [];
                        var outstanding = (cp.Rendering ?? []).Union(f.Gaps.Select(x => x.AsKeys())).ToArray();
                        if (outstanding.Length > 256)
                            return Finish(Stage.STALLED, "Too many unresolved message rows");
                        if (outstanding.Length != cp.Rendering?.Length)
                        {
                            // Freeze the bottom even if a middle row isn't readable yet.
                            if (!ready && !seeking && f.Bottom && snapshotTip == null)
                            {
                                var last = f.Gaps.LastOrDefault(g => g.Right == null && g.Id != null);
                                snapshotTip = last?.AsKeys().Id ?? f.Rows.LastOrDefault(x => x.Stable)?.Key;
                            }
                            cp = SaveEvidence(cp with { Rendering = outstanding, StartTip = cp.Latest.Length == 0 ? snapshotTip : null });
                        }
                        if (!await WaitForRender()) return Finish(Stage.STALLED, "Message still loading. Resume this scan.");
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
                    f = f with { Rows = groups.Select(MessageIdentityEngine.Merge).ToArray() };
                    waiting = 0;
                }
                catch (Exception e) when (e is TimeoutException or CoverageException or System.Runtime.InteropServices.COMException)
                {
                    roleMismatch = pendingRepair = renderedProof = null;
                    stable = 0;
                    if (++waiting > 15) return Finish(Stage.STALLED, "Page unavailable. Reopen the selected chat and resume.");
                    Report(Stage.RECOVERING, "Waiting for a stable transcript");
                    await control.Wait(Math.Min(4000, waiting * 450), ct); continue;
                }
                if (control.Paused) { stable = 0; pendingRepair = roleMismatch = null; continue; }
                var rows = f.Rows; var keys = rows.Select(x => x.Key).ToArray();
                if (cp.Rendering is { Length: > 0 } outstandingRows)
                {
                    // Resume can cross known windows on its way to the saved edge.
                    var positions = outstandingRows.Select(g => g.Locate(keys)).ToArray();
                    if (positions.All(x => x >= 0))
                    {
                        var proof = Evidence(rows);
                        if (renderedProof != proof)
                        {
                            renderedProof = proof;
                            if (!await WaitForRender()) return Finish(Stage.STALLED, "Changing message rows");
                            continue;
                        }
                        confirmed = positions.Select(i => keys[i]).Distinct().ToArray();
                        if (store.AllKnown(cp.Id, confirmed))
                        {
                            cp = SaveEvidence(cp with { Rendering = null });
                            renderAttempts = 0;
                            confirmed = [];
                        }
                    }
                    else if (seeking && Array.IndexOf(keys,anchor[0]) == 0 && !f.Top &&
                        store.AllKnown(cp.Id, keys) &&
                        keys.Take(Math.Min(anchor.Length, keys.Length)).SequenceEqual(anchor.Take(keys.Length)))
                    {
                        if (++seekRetry >= 3 || ready)
                        {
                            if (seekRetry > 6) return Finish(Stage.STALLED, "Loading edge not found");
                            ready = true;
                            await adapter.MoveAsync(thread, "careful", ct);
                            await control.Wait(control.Interval,ct);
                            continue;
                        }
                    }
                    else if ((!seeking || keys.Contains(anchor[0])) && (!incremental || confirmed.Length == 0))
                    {
                        renderedProof = null;
                        if (!await WaitForRender()) return Finish(Stage.STALLED, "Unverified message order. Resume this scan.");
                        continue;
                    }
                }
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
                        if (!seeking)
                        {
                            startup.UnionWith(keys);
                            if (startup.Count > 50000) return Finish(Stage.STALLED, "Unstable initial history");
                        }
                        var value = Evidence(rows);
                        stable = signature == value ? stable + 1 : 0; signature = value;
                        if (stable >= 2)
                        {
                            if (!seeking && startup.Except(keys).Any())
                                return Finish(Stage.STALLED, "Messages disappeared before the first checkpoint");
                            ready = true; latest = keys; stable = 0;
                        }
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
                if (!seeking && !incremental && cp.Pending == null && before.Length >= 2 && f.Transient is { Length: > 0 })
                {
                    var candidates = new Dictionary<int, string>();
                    foreach (var trio in f.Transient)
                    {
                        if (trio.Length != 3 || trio.Any(string.IsNullOrEmpty))
                            return Finish(Stage.STALLED, "Malformed change evidence");
                        var left = Array.IndexOf(before, "I"+Token.Hash(trio[0]));
                        var mid = "I"+Token.Hash(trio[1]);
                        if (left < 0 || left+1 >= before.Length || before[left+1] != "I"+Token.Hash(trio[2]) ||
                            keys.Contains(mid) || store.Has(cp.Id,mid)) continue;
                        if (candidates.TryGetValue(left, out var other) && other!=mid)
                            return Finish(Stage.STALLED, "Several transient messages in one gap. Recount.");
                        candidates[left]=mid;
                    }
                    if (candidates.Count>0)
                    {
                        var expected=before.ToList();
                        foreach(var entry in candidates.OrderByDescending(x=>x.Key)) expected.Insert(entry.Key+1,entry.Value);
                        cp=store.Save(cp with {Pending=expected.ToArray(),PendingCount=candidates.Count,PendingProof=null});
                    }
                }
                // A witnessed insertion is a durable obligation. Losing the DOM row,
                // pausing, or reopening the app cannot silently clear it.
                if (!incremental && cp.Pending is { Length: > 0 } pending)
                {
                    int startAt = Array.IndexOf(keys, pending[0]);
                    if (!seeking || startAt >= 0)
                    {
                        var candidate = startAt >= 0 && keys.Skip(startAt).Take(pending.Length).SequenceEqual(pending)
                            ? Evidence(rows[startAt..(startAt + pending.Length)]) : null;
                        if (candidate == null || pendingRepair != candidate || cp.PendingProof != null && candidate != cp.PendingProof)
                        {
                            pendingRepair = candidate;
                            if (++pendingReads > 5) return Finish(Stage.STALLED, "Unresolved late message. Resume to verify.");
                            Report(Stage.RECOVERING, "Verifying previously seen message IDs");
                            await control.Wait(Math.Max(350, control.Interval), ct);
                            continue;
                        }
                        // Re-enter the ordinary insertion path only for the exact saved window.
                        before = cp.Previous;
                        if (MessageIdentityEngine.Insertions(before, pending) == null)
                            return Finish(Stage.STALLED, "Saved window changed");
                        seeking = false;
                        rows = rows[startAt..(startAt + pending.Length)];
                        keys = pending;
                    }
                }
                if (!incremental && !seeking && cp.Pending == null &&
                    MessageIdentityEngine.Insertions(before, keys) is { Length: > 0 } witnessed)
                {
                    // Capture an insertion before delayed media validation can defer the frame.
                    cp = store.Save(cp with { Pending = keys, PendingCount = witnessed.Length, PendingProof = Evidence(rows) });
                }
                // Same ID can resolve to a call card after text has rendered.
                // Do not certify a total when the counted role/event classification changed.
                if (!incremental && !seeking && priorRoles.Count > 0)
                {
                    var changes = new List<Item>();
                    foreach (var row in rows)
                    {
                        if (!priorRoles.TryGetValue(row.Key, out var prior)) continue;
                        if (prior.Role != row.Role || prior.Event != row.Event || row.Role==2 && prior.Sender!=row.Sender)
                        {
                            changes.Add(row);
                            continue;
                        }
                        if (!MessageIdentityEngine.Promotion(prior.Kind, row.Kind) &&
                            !(cp.Protocol >= 5 && prior.Kind == "photo" && row.Kind == "photo" && row.PhotoCount > 1)) continue;
                        // Players can briefly disappear on resume. Reuse an already
                        // verified classification without adding another correction.
                        if (store.Disagreement(cp.Id, row, false) == null)
                            priorRoles[row.Key] = (row.Role, row.Event, row.Kind, row.Sender);
                        else changes.Add(row);
                    }
                    if (changes.Count > 0)
                    {
                        string proof = Evidence(changes.ToArray());
                        if (++conflictBudget > 12) return Finish(Stage.STALLED, "Unstable message evidence");
                        if (roleMismatch != proof) mismatchReads = 0;
                        roleMismatch = proof;
                        if (++mismatchReads >= 3)
                        {
                            if (changes.Any(x => priorRoles[x.Key].Role != x.Role || x.Role==2 && priorRoles[x.Key].Sender!=x.Sender))
                                return Finish(Stage.STALLED, "Changed sender role. Saved the last count.");
                            if (changes.Any(x => priorRoles[x.Key].Event != x.Event))
                                return Finish(Stage.STALLED, "Changed event classification. Saved the last count.");
                            if (store.ConfirmBatch(cp, changes) is not { } corrected)
                                return Finish(Stage.STALLED, "Unverified media change");
                            cp = corrected;
                            foreach (var row in changes) priorRoles[row.Key] = (row.Role, row.Event, row.Kind, row.Sender);
                            roleMismatch = null;
                            conflictBudget = 0;
                            continue;
                        }
                        stable = 0;
                        Report(Stage.RECOVERING, "Rechecking delayed sender or media");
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
                    var proof = Evidence(rows);
                    stable = 0;
                    if (pendingRepair != proof)
                    {
                        if (++gaps > 6) return Finish(Stage.STALLED, "Changing message order");
                        pendingRepair = proof;
                        if (cp.Pending == null) return Finish(Stage.STALLED, "Unverified insertion");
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
                    cp = store.Commit(cp with { Pending = null, PendingProof = null, PendingCount = 0, Recovered = cp.Recovered + inserted.Length },
                        inserted.Select(i => rows[i]).ToArray(), keys, names, ct, tip, confirmed);
                    priorRoles = rows.ToDictionary(x => x.Key, x => (x.Role, x.Event, x.Kind, x.Sender));
                    before = keys;
                    pendingRepair = null;
                    pendingReads = gaps = idle = 0;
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
                    // Try nearby overlapping rows first. Never advance totals from coordinates.
                    if (!incremental && !seeking && adapter is IPositionHint && localTries < 2 &&
                        keys.Length >= 3 && before.Length >= 3 && !keys.Contains(before[0]))
                    {
                        localTries++;
                        bool onNewerSide = store.AllKnown(cp.Id, keys);
                        Report(Stage.RECOVERING, "Checking nearby saved rows");
                        await adapter.MoveAsync(thread, onNewerSide ? "careful" : "backtrack", ct);
                        await control.Wait(control.Interval, ct);
                        continue;
                    }
                    if (++gaps > 3)
                    {
                        if (incremental || cp.Previous.Length == 0 || ++restarts > 2)
                            return Finish(Stage.STALLED, "History gap. Last verified count preserved.");
                        cp = cp with { Restarts = cp.Restarts + 1 };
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
                            if (at >= 0 || ++seekRetry > 4)
                            {
                                var disputed = (unresolved ?? []).Concat(keys.Skip(low).Take(Math.Max(0,high-low+1))
                                    .Where(key => !store.Has(cp.Id,key))).Distinct().ToArray();
                                cp = cp with { Review = disputed };
                                return Finish(Stage.STALLED, "Unverified message inside saved history");
                            }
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
                            {
                                cp = cp with { Review=unresolved };
                                return Finish(Stage.STALLED, "Unresolved history gap");
                            }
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
                            if (!incremental && mismatchReads >= 3 && changed.Reason == "media classification" &&
                               store.ConfirmMedia(cp, changed.Row) is { } corrected)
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
                            if (cp.Rendering != null && (confirmed.Length == 0 ||
                                confirmed.Except(additions.Select(x => x.Key)).Any(k => !store.Has(cp.Id,k))))
                                return Finish(Stage.STALLED,"Unverified update rows");
                            if (additions.Select(x=>x.Key).Distinct().Count()!=additions.Count ||
                                store.AnyKnown(cp.Id, additions.Select(x => x.Key).ToArray()))
                                return Finish(Stage.STALLED, "Unexpected old message after the update boundary.");
                            cp = store.Commit(cp with { State = "PROCESSING_MESSAGES", UpdatedOnly = true }, additions, cp.Previous, names, ct, latest, confirmed);
                            return Finish(Stage.COMPLETED, "New records added. Older edits and deletions were not rechecked.");
                        }
                        if (store.AnyKnown(cp.Id, keys[..at]))
                            return Finish(Stage.STALLED, "Reordered history. Saved count preserved.");
                        seeking = false;
                        // Only saved records can be used as future recovery anchors.
                        keys = keys[..(at + savedSegment.Length)];
                        cp = store.Commit(cp, rows[..at], keys, names, ct, confirmed: confirmed);
                        if (at > 0) restarts = 0;
                    }
                    else Report(Stage.RECOVERING, "Seeking saved boundary without adding records");
                }
                else if (match.Take > 0)
                {
                    if (store.AnyKnown(cp.Id, keys[..match.Take]))
                        return Finish(Stage.STALLED, "Repeated history before the boundary.");
                    cp = store.Commit(cp, rows[..match.Take], keys, names, ct, cp.Latest.Length == 0 ? latest : null, confirmed);
                    // Limit retries per saved edge, not per multi-hour conversation.
                    knownSkips = restarts = 0;
                    Report(Stage.PROCESSING_MESSAGES, "Saved overlapping batch", match.Take);
                }
                if (cp.Rendering == null)
                {
                    renderAttempts = 0;
                    renderedProof = null;
                    confirmed = [];
                }
                else if (!seeking && !incremental && cp.Pending == null)
                    return Finish(Stage.STALLED, "Uncommitted message rows");
                bool moved = lastPosition != f.Position || lastHeight != f.Height || match.Take > 0;
                idle = moved ? 0 : idle + 1;
                if (match.Take > 0) continuous = 0; else if (++continuous > 160) return Finish(Stage.STALLED, "No new history evidence");
                lastHeight = f.Height; lastPosition = f.Position;
                if (match.Take > 0)
                {
                    before = keys;
                    if (!seeking && !incremental) priorRoles = rows.Take(keys.Length).ToDictionary(x => x.Key, x => (x.Role, x.Event, x.Kind, x.Sender));
                }
                stable = f.Top && f.Evidence && !moved ? stable + 1 : 0;
                if (stable >= 5)
                {
                    if (seeking || incremental) return Finish(Stage.STALLED, "Boundary not found. Use full recount.");
                    if (cp.Total == 0 || cp.Ambiguous || !cp.Balanced) return Finish(Stage.PARTIALLY_COMPLETED, "Boundary reached with uncertain identities.");
                    return Finish(Stage.COMPLETED, "Accessible boundary verified. Unavailable history remains outside coverage.");
                }
                if (match.Take > 0) { localTries = nudges = 0; triedHint = false; }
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
                control.ObserveClean(!seeking && !incremental && cp.Awaiting == 0 &&
                    match.Shared >= 3 && gaps == 0 && !triedHint && localTries == 0 && !f.Top);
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
