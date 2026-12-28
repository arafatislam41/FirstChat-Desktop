using System.Diagnostics;
namespace FirstChat;

public sealed record ProgressInfo(Checkpoint Session, string Detail, int Batch = 0);
public sealed class Counter(IConversationAdapter adapter, Store store, ScanControl control, Action<ProgressInfo> progress)
{
    static string LegacyEvidence(Item[] items) => Token.Hash(string.Join('|', items.Select(x => x.Key + x.Role + x.Kind + x.PhotoCount)));
    static string Identity(Item[] items) => "v2:" + Token.Hash(string.Join('|',items.Select(x =>
        x.Key + x.Role + (x.Event ? "E" : "M") + (x.Role==2 ? Token.Hash(x.Sender!) : ""))));
    static string Evidence(Item[] items) => Identity(items) + LegacyEvidence(items);
    internal static bool Compatible(Checkpoint cp,Item[] items)
    {
        if(cp.PendingProof==null) return true;
        if(cp.PendingKinds is not { } kinds) return LegacyEvidence(items)==cp.PendingProof;
        if(Identity(items)!=cp.PendingProof || kinds.Length!=items.Length ||
            cp.PendingPhotos is not { } photos || photos.Length!=items.Length) return false;
        for(int i=0;i<items.Length;i++)
        {
            var row=items[i];
            if(row.Kind!=kinds[i] && !MessageIdentityEngine.Promotion(kinds[i],row.Kind) ||
                row.Kind=="photo" && row.PhotoCount<photos[i]) return false;
        }
        return true;
    }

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
        string? edgeProof=null;
        int edgeChanges=0;
        int pauseSequence=control.PauseSequence;
        HistoryLoading? history=null;
        history=new HistoryLoading(control,reason=>Report(reason==HistoryBlock.Offline ? Stage.WAITING_FOR_NETWORK :
            reason==HistoryBlock.Call ? Stage.RECOVERING : Stage.LOADING_HISTORY,HistoryLoading.Describe(reason)));
        string? pendingRepair = null;
        int pendingReads = 0;
        bool locatingTip=false;
        int tipProbes=0;
        int localTries = 0;
        bool inSaved = false;
        bool reviewEdge = false;
        bool postCutoffRendering = false;
        var priorRoles = new Dictionary<string, (int Role, bool Event, string Kind, string? Sender, int Photos)>();
        string? roleMismatch = null;
        int mismatchReads = 0, conflictBudget = 0;
        string? snapshotTip = seeking || incremental ? null : start.StartTip;
        string? renderedProof = null;
        void ResetReads()
        {
            edgeChanges=0;
            stable=0;
            signature="";
            edgeProof=renderedProof=roleMismatch=pendingRepair=null;
        }
        async Task<bool> ReadyToSave()
        {
            if(await history.Guard(adapter,thread,ct)) return true;
            ResetReads();
            return false;
        }
        string[] confirmed = [];
        Checkpoint SaveEvidence(Checkpoint updated) => incremental ? updated : store.Save(updated);
        async Task WaitForRender()
        {
            stable = 0;
            roleMismatch = pendingRepair = null;
            await history.Wait(HistoryBlock.Loading,ct);
        }
        int knownSkips = 0;
        int seekRetry = 0;
        bool nearAnchor = false;
        string[]? unresolved = null;
        bool triedHint = false;
        double lastPosition = double.NaN, lastHeight = 0;
        var additions = new List<Item>();
        var stagedIndex = new Dictionary<string,int>();
        bool KnowsStartup(string key) => key==snapshotTip ||
            cp.StartupPrefix?.Contains(key)==true || cp.StartupExtra?.Contains(key)==true ||
            cp.Rendering?.Any(g=>g.Left==key || g.Right==key || g.Id==key || g.Replacement==key)==true;
        void Report(Stage s, string detail, int count = 0)
        {
            cp = cp with { State = s.ToString(), Seconds = start.Seconds + (long)clock.Elapsed.TotalSeconds, History=history?.Stats };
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
                (start.Review != null || start.State=="STALLED" && start.Awaiting==0 ||
                    start.Rendering?.Any(g=>g.Replacement!=null && g.Left!=null && g.Right!=null &&
                        store.AllKnown(start.Id,[g.Left,g.Right]))==true ||
                    start.Pending is {Length:>0} &&
                    (start.Rendering is {Length:>0} || start.PendingKinds!=null || start.PendingProof==null));
            if (review) cp = cp with { Review = start.Review ?? [], LastReview=null };
            Report(Stage.INITIALIZING, "Checking thread"); if (!incremental) cp = store.Save(cp);
            if (review)
            {
                // The comparison is in memory. Totals stay frozen until the
                // entire saved interval and candidate additions are verified.
                var interval = new SavedRange(adapter,store,cp,control,history);
                var verified = await interval.Verify(ct,(seen,required,unseen) =>
                {
                    if (!cp.Review!.SequenceEqual(unseen) || cp.Rendering!=interval.Outstanding)
                        cp = store.Save(cp with { Review = unseen, Rendering=interval.Outstanding });
                    Report(Stage.RECOVERING,$"Rechecking saved range {seen}/{required}");
                });
                if (verified == null)
                {
                    cp = cp with {LastReview=interval.Summary};
                    return Finish(Stage.STALLED,SavedRange.Describe(cp.LastReview.Reason));
                }
                cp = store.Commit(cp with { Review=null, Rendering=interval.Outstanding, Pending=null, PendingProof=null, PendingKinds=null,
                    PendingPhotos=null, PendingCount=0, Recovered=cp.Recovered+verified.Additions.Count(x=>!x.Event) },
                    verified.Additions,verified.Edge,names,ct,verified.Tip,corrections:verified.Corrections,verifiedOrder:verified.Order);
                anchor = cp.Previous;
                ready = true;
                reviewEdge = verified.Probed;
                Report(Stage.RECOVERING,"Saved range verified. Checking the original edge.");
            }
            while (true)
            {
                await control.Wait(0, ct);
                if(pauseSequence!=control.PauseSequence)
                {
                    ResetReads();
                    pauseSequence=control.PauseSequence;
                }
                if (string.IsNullOrEmpty(thread)) return Finish(Stage.WAITING_FOR_CONVERSATION, "Select a conversation");
                Frame f;
                try
                {
                    f = await adapter.ObserveAsync(thread, ct);
                    if (f.Route != thread) return Finish(Stage.WAITING_FOR_CONVERSATION, "Thread changed");
                    if (f.Lost) return Finish(Stage.STALLED, "Page changed too quickly. Check the last saved boundary.");
                    if (f.CallActive || f.Block!=HistoryBlock.None)
                    {
                        ResetReads();
                        await history.Wait(f.CallActive ? HistoryBlock.Call : f.Block,ct);
                        continue;
                    }
                    history.ClearReason();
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
                            // An in-place replacement leaves another visible row
                            // between the two anchors. It cannot stand in for the old ID.
                            int right = Array.IndexOf(mounted,trio[2]);
                            int middle = Array.IndexOf(mounted,trio[1]);
                            if (left < 0 || right<=left || middle>left && middle<right ||
                                store.Has(cp.Id,"I"+Token.Hash(trio[1]))) continue;
                            int old = Array.IndexOf(before,"I"+Token.Hash(trio[0]));
                            if (middle<0 && right==left+1 && !seeking && !incremental && cp.Pending == null && old>=0 && old+1<before.Length &&
                                before[old+1]=="I"+Token.Hash(trio[2])) continue;
                            // Both sightings matter. If the original returns but
                            // its replacement disappears, the gap is still open.
                            if(right==left+1) slots.Add(new(trio[0],trio[1],trio[2]));
                            else
                            {
                                for(int i=left+1;i<right;i++)
                                {
                                    if(slots.Count>=256) return Finish(Stage.STALLED,"Too many unresolved message rows");
                                    slots.Add(new(trio[0],trio[1],trio[2],mounted[i]));
                                }
                            }
                        }
                        if (slots.Count>0) f=f with { Gaps=slots.ToArray() };
                    }
                    if (!incremental && f.Gaps is {Length:>0})
                        f=f.ExcludeLaterGaps(cp.Latest.LastOrDefault() ?? snapshotTip,
                            key=>store.Has(cp.Id,key) || cp.Pending?.Contains(key)==true || cp.Review?.Contains(key)==true ||
                                cp.StartupPrefix?.Contains(key)==true || cp.StartupExtra?.Contains(key)==true ||
                                cp.Rendering?.Any(g=>g.Id==key || g.Replacement==key)==true);
                    // A disconnected arrival window cannot extend a frozen snapshot.
                    // Wait for busy content, but do not make its IDs mandatory on disk.
                    // If the cutoff itself disappeared without a slot, retain any
                    // post-known gaps as unplaced until the cutoff returns.
                    RenderGap[]? pendingGaps = f.Gaps is { Length: > 0 } ? f.Gaps.Select(x => x.AsKeys()).ToArray() : null;
                    if(pendingGaps is {Length:>0} && !incremental &&
                        (seeking && !inSaved || !seeking && !ready && snapshotTip!=null))
                    {
                        var cutoff=cp.Latest.LastOrDefault() ?? snapshotTip;
                        var mountedKeys=f.Rows.Where(row=>row.Stable).Select(row=>row.Key).ToArray();
                        var visibleKeys=mountedKeys.Concat(pendingGaps.Select(g=>g.Id).OfType<string>()).ToArray();
                        bool related=seeking
                            ? store.AnyKnown(cp.Id,visibleKeys) || visibleKeys.Any(key=>
                                cp.Pending?.Contains(key)==true ||
                                cp.Rendering?.Any(g=>g.Id==key || g.Replacement==key)==true)
                            : visibleKeys.Any(KnowsStartup);
                        if(!related)
                        {
                            pendingGaps=null;
                            f=f with {Gaps=null};
                        }
                        else if(cutoff!=null && !visibleKeys.Contains(cutoff))
                        {
                            bool KnownHistory(string key)=>seeking
                                ? store.Has(cp.Id,key) || cp.Pending?.Contains(key)==true || cp.Review?.Contains(key)==true ||
                                    cp.Rendering?.Any(g=>!g.Unplaced && (g.Left==key || g.Right==key || g.Id==key || g.Replacement==key))==true
                                : key==snapshotTip || cp.StartupPrefix?.Contains(key)==true || cp.StartupExtra?.Contains(key)==true ||
                                    cp.Rendering?.Any(g=>!g.Unplaced && (g.Left==key || g.Right==key || g.Id==key || g.Replacement==key))==true;
                            int lastKnown=Array.FindLastIndex(mountedKeys,KnownHistory);
                            var chain=new Dictionary<string,RenderGap>();
                            foreach(var g in pendingGaps)
                                if(g.Id!=null) chain[g.Id]=g;
                            int RightRoot(string? key)
                            {
                                int steps=0;
                                while(key!=null)
                                {
                                    int pos=Array.IndexOf(mountedKeys,key);
                                    if(pos>=0) return pos;
                                    if(!chain.TryGetValue(key,out var adj) || ++steps>chain.Count) break;
                                    key=adj.Right;
                                }
                                return -1;
                            }
                            for(int i=0;i<pendingGaps.Length;i++)
                            {
                                var g=pendingGaps[i];
                                if(g.Id!=null && KnownHistory(g.Id) || g.Replacement!=null && KnownHistory(g.Replacement)) continue;
                                int to=RightRoot(g.Right);
                                if(lastKnown<0 || to<0 || to>lastKnown)
                                    pendingGaps[i]=g with {Unplaced=true};
                            }
                        }
                    }
                    if (pendingGaps is { Length: > 0 })
                    {
                        renderedProof = null;
                        confirmed = [];
                        var outstanding = (cp.Rendering ?? []).Union(pendingGaps).ToArray();
                        if (outstanding.Length > 256)
                            return Finish(Stage.STALLED, "Too many unresolved message rows");
                        if (outstanding.Length != cp.Rendering?.Length)
                        {
                            // Freeze the bottom even if a middle row isn't readable yet.
                            if (!ready && !seeking && f.Bottom && snapshotTip == null)
                            {
                                var last = f.Gaps!.LastOrDefault(g => g.Right == null && g.Id != null);
                                snapshotTip = last?.AsKeys().Id ?? f.Rows.LastOrDefault(x => x.Stable)?.Key;
                            }
                            cp = SaveEvidence(cp with { Rendering = outstanding, StartTip = cp.Latest.Length == 0 ? snapshotTip : null });
                        }
                        await WaitForRender();
                        continue;
                    }
                    if (f.Busy || f.Rows.Length==0)
                    {
                        ResetReads();
                        await history.Wait(HistoryBlock.Loading,ct);
                        continue;
                    }
                    // Transient unkeyed call banners must never become anchors.
                    var visible = f.Rows.Where(x => !x.Event || x.Stable).ToArray();
                    if (visible.Length == 0 || visible.Any(x => !x.Stable))
                    {
                        ResetReads();
                        await history.Wait(HistoryBlock.Loading,ct);
                        continue;
                    }
                    var merged = MessageIdentityEngine.MergeWindow(visible);
                    cp = cp with { SeenAgain = cp.SeenAgain + visible.Length - merged.Length };
                    f = f with { Rows = merged };
                    waiting = 0;
                }
                catch (Exception e) when (e is TimeoutException or CoverageException or System.Runtime.InteropServices.COMException)
                {
                    ResetReads();
                    if (++waiting > 15) return Finish(Stage.STALLED, "Page unavailable. Reopen the selected chat and resume.");
                    Report(Stage.RECOVERING, "Waiting for a stable transcript");
                    await control.Wait(Math.Min(4000, waiting * 450), ct); continue;
                }
                if (control.Paused) { stable = 0; pendingRepair = roleMismatch = null; continue; }
                var rows = f.Rows; var keys = rows.Select(x => x.Key).ToArray();
                // A crash can leave only a cutoff and a pending gap, with no
                // clean startup window. A short move can expose just the cutoff
                // with newer arrivals still displacing its older neighbours.
                if(!ready && !seeking && !incremental && snapshotTip!=null)
                {
                    if(!f.Bottom && !locatingTip)
                    {
                        if(++idle>60) return Finish(Stage.STALLED,"Latest accessible position could not be established");
                        ResetReads();
                        await history.Move(adapter,thread,"latest",ct);
                        await control.Wait(control.Interval,ct);
                        continue;
                    }
                    int tip=Array.IndexOf(keys,snapshotTip);
                    bool clipped=tip>=0 && tip<keys.Length-1 && !f.Top &&
                        cp.Rendering?.Any(g=>(g.Left==null || !keys.Contains(g.Left)) && g.Locate(keys)<0)==true;
                    if(tip<0 || clipped)
                    {
                        ResetReads();
                        if(!clipped && (f.Top || keys.Any(KnowsStartup) ||
                           cp.StartupPrefix==null && cp.Rendering==null && cp.StartupExtra==null))
                            await history.Wait(HistoryBlock.Loading,ct);
                        else
                        {
                            if(++tipProbes>250) return Finish(Stage.STALLED,"Initial message no longer visible.");
                            if(tipProbes>=4 || clipped)
                            {
                                locatingTip=true;
                                await history.Move(adapter,thread,"careful",ct);
                            }
                            await control.Wait(control.Interval,ct);
                        }
                        continue;
                    }
                }
                if (cp.Rendering is { Length: > 0 } outstandingRows)
                {
                    if (!incremental && postCutoffRendering && cp.Latest.Length > 0 &&
                        outstandingRows.Any(g => !g.Unplaced) &&
                        (keys.Contains(cp.Latest[^1]) || store.AnyKnown(cp.Id, keys)))
                        return Finish(Stage.STALLED, "Saved evidence extends beyond the cutoff. Keep this result and recount separately.");
                    int LocateGap(RenderGap g)
                    {
                        int pos = g.Locate(keys);
                        if (pos >= 0) return pos;
                        if (g.Unplaced && !incremental && cp.Previous.Length > 0 &&
                            g.Right != null && !keys.Contains(g.Right) && store.Has(cp.Id, g.Right) &&
                            keys.Contains(cp.Previous[0]))
                            return (g with { Right = cp.Previous[0] }).Locate(keys);
                        return -1;
                    }
                    // Resume can cross known windows on its way to the saved edge.
                    var positions = outstandingRows.Select(LocateGap).ToArray();
                    if (positions.All(x => x >= 0))
                    {
                        var proof = Evidence(rows);
                        if (renderedProof != proof)
                        {
                            renderedProof = proof;
                            await WaitForRender();
                            continue;
                        }
                        var cutoffKey = !incremental ? cp.Latest.LastOrDefault() ?? snapshotTip : null;
                        int frozen = cutoffKey != null ? Array.IndexOf(keys, cutoffKey) : -1;
                        bool ProtectedKey(string key) => store.Has(cp.Id, key) || cp.Pending?.Contains(key) == true ||
                            cp.Review?.Contains(key) == true || cp.StartupPrefix?.Contains(key) == true ||
                            cp.StartupExtra?.Contains(key) == true;
                        bool AfterCutoff(RenderGap g, int pos) =>
                            g.Unplaced && frozen >= 0 && pos > frozen &&
                            (g.Id != null ? !ProtectedKey(g.Id) : g.Left != null && Array.IndexOf(keys, g.Left) >= frozen) &&
                            (g.Right == null || Array.IndexOf(keys, g.Right) > frozen) &&
                            (g.Replacement == null || Array.IndexOf(keys, g.Replacement) > frozen && !ProtectedKey(g.Replacement));
                        var waived = new List<RenderGap>();
                        var remainingGaps = new List<RenderGap>();
                        var confirmedList = new List<string>();
                        for (int i = 0; i < outstandingRows.Length; i++)
                        {
                            var gap = outstandingRows[i];
                            if (AfterCutoff(gap, positions[i]))
                            {
                                waived.Add(gap);
                                continue;
                            }
                            remainingGaps.Add(gap);
                            if (gap.Id != null)
                            {
                                confirmedList.Add(keys[positions[i]]);
                                if (gap.Replacement != null) confirmedList.Add(gap.Replacement);
                            }
                            else
                            {
                                int rightIdx = gap.Right != null ? Array.IndexOf(keys, gap.Right) : -1;
                                if (rightIdx < 0 && cp.Previous.Length > 0) rightIdx = Array.IndexOf(keys, cp.Previous[0]);
                                if (rightIdx > positions[i]) confirmedList.AddRange(keys[positions[i]..rightIdx]);
                            }
                        }
                        confirmed = confirmedList.Distinct().ToArray();
                        // Older releases could retain a post-cutoff obligation.
                        // Never waive it or move the cutoff to make totals agree.
                        if(!incremental && cp.Latest.Length>0 && frozen>=0 &&
                           confirmed.Any(key=>Array.IndexOf(keys,key)>frozen))
                            return Finish(Stage.STALLED,"Saved evidence extends beyond the cutoff. Keep this result and recount separately.");
                        if (!incremental && seeking && !inSaved && (f.Bottom || ready) && cp.Latest.Length > 0 &&
                            remainingGaps.Any(g => !g.Unplaced) && !store.AnyKnown(cp.Id, keys) &&
                            !store.AllKnown(cp.Id, confirmed))
                            postCutoffRendering = true;
                        if (waived.Count > 0)
                        {
                            if (!await ReadyToSave()) continue;
                            cp = SaveEvidence(cp with { Rendering = remainingGaps.Count > 0 ? remainingGaps.ToArray() : null });
                            if (cp.Rendering == null) confirmed = [];
                        }
                        if (cp.Rendering != null && confirmed.Length > 0 && store.AllKnown(cp.Id, confirmed))
                        {
                            if(!await ReadyToSave()) continue;
                            cp = SaveEvidence(cp with { Rendering = null });
                            confirmed = [];
                        }
                    }
                    else if (seeking && !f.Top &&
                        (Array.IndexOf(keys,anchor[0]) == 0 && store.AllKnown(cp.Id, keys) &&
                         keys.Take(Math.Min(anchor.Length, keys.Length)).SequenceEqual(anchor.Take(keys.Length)) ||
                         keys.Contains(anchor[0]) && outstandingRows.All(g => g.Unplaced && g.Left != null && !keys.Contains(g.Left))))
                    {
                        if (++seekRetry >= 3 || ready)
                        {
                            if (seekRetry > 6) return Finish(Stage.STALLED, "Loading edge not found");
                            ready = true;
                            await history.Move(adapter,thread, "careful", ct);
                            await control.Wait(control.Interval,ct);
                            continue;
                        }
                    }
                    else if ((!seeking || keys.Contains(anchor[0])) && (!incremental || confirmed.Length == 0))
                    {
                        renderedProof = null;
                        await WaitForRender();
                        continue;
                    }
                }
                // Check every bracketed ID even when the viewport skipped the
                // cutoff or a saved anchor no longer matches as one block.
                HashSet<string>? known=null;
                if(seeking && cp.Pending==null)
                {
                    known=store.KnownKeys(cp.Id,keys);
                    int first=Array.FindIndex(keys,known.Contains), last=Array.FindLastIndex(keys,known.Contains);
                    if(first>=0 && last-first+1>known.Count)
                    {
                        cp=cp with { Review=keys[first..(last+1)].Where(k=>!known.Contains(k)).ToArray() };
                        return Finish(Stage.STALLED,"Unverified message inside saved history");
                    }
                }
                if (!ready)
                {
                    if (!f.Bottom && !locatingTip) { await history.Move(adapter,thread, "latest", ct); stable = 0; }
                    else
                    {
                        // Freeze at the first reliable bottom even if the chat keeps receiving messages.
                        if(snapshotTip==null)
                        {
                            snapshotTip=keys[^1];
                        }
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
                        bool suffix=true;
                        if (!seeking && !incremental)
                        {
                            var proof=StartupOrder.Observe(cp,keys,out suffix,out var conflict);
                            if(proof!=cp || cp.StartTip==null)
                                cp=store.Save(proof with {StartTip=snapshotTip});
                            if(conflict) return Finish(Stage.STALLED,"Changed startup order");
                        }
                        var value = Evidence(rows);
                        stable = signature == value ? stable + 1 : 0; signature = value;
                        if (stable >= 2)
                        {
                            if (!suffix)
                            {
                                ResetReads();
                                idle=0;
                                await history.Wait(HistoryBlock.Loading,ct);
                                continue;
                            }
                            locatingTip=false;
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
                if(cp.StartTip==null && cp.StartupPrefix is {Length:>0} prefix && cp.Previous.Length>0 &&
                    Array.IndexOf(keys,cp.Previous[0]) is int edgeIndex && edgeIndex>=0 &&
                    keys.Skip(edgeIndex).Intersect(prefix).Any())
                    return Finish(Stage.STALLED,"Changed startup order");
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
                        if (candidate == null)
                        {
                            ResetReads();
                            await history.Wait(HistoryBlock.Loading,ct);
                            continue;
                        }
                        if (pendingRepair != candidate || !Compatible(cp,rows[startAt..(startAt+pending.Length)]))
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
                    cp = store.Save(cp with { Pending = keys, PendingCount = witnessed.Length, PendingProof = Identity(rows),
                        PendingKinds = rows.Select(row=>row.Kind).ToArray(), PendingPhotos = rows.Select(row=>row.PhotoCount).ToArray() });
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
                            !(cp.Protocol >= 5 && prior.Kind == "photo" && row.Kind == "photo" && row.PhotoCount > Math.Max(1,prior.Photos))) continue;
                        // Players can briefly disappear on resume. Reuse an already
                        // verified classification without adding another correction.
                        if (store.Disagreement(cp.Id, row, false,cp.ParticipantScope,cp.Protocol) == null)
                            priorRoles[row.Key] = (row.Role, row.Event, row.Kind, row.Sender, row.PhotoCount);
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
                            if(!await ReadyToSave()) continue;
                            if (store.ConfirmBatch(cp, changes) is not { } corrected)
                                return Finish(Stage.STALLED, "Unverified media change");
                            cp = corrected;
                            foreach (var row in changes) priorRoles[row.Key] = (row.Role, row.Event, row.Kind, row.Sender, row.PhotoCount);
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
                    // The latest snapshot and this window may overlap only in part.
                    int left=Array.IndexOf(keys,tip.FirstOrDefault() ?? "");
                    int right=Array.IndexOf(keys,tip.LastOrDefault() ?? "");
                    if(left<0 && tip.Contains(keys[0])) left=0;
                    if(right<0 && tip.Contains(keys[^1])) right=keys.Length-1;
                    if(left>=0 && right>left)
                    {
                        int offset=Array.IndexOf(tip,keys[left]), end=Array.IndexOf(tip,keys[right]);
                        var overlap=keys[left..(right+1)];
                        if(end>offset && overlap.Where(before.Contains).SequenceEqual(tip[offset..(end+1)]))
                            tip=[..tip[..offset],..overlap,..tip[(end+1)..]];
                    }
                    if(!await ReadyToSave()) continue;
                    cp = store.Commit(cp with { Pending = null, PendingProof = null, PendingKinds=null, PendingPhotos=null,
                        PendingCount = 0, Recovered = cp.Recovered + inserted.Count(i=>!rows[i].Event) },
                        inserted.Select(i => rows[i]).ToArray(), keys, names, ct, tip, confirmed);
                    priorRoles = rows.ToDictionary(x => x.Key, x => (x.Role, x.Event, x.Kind, x.Sender, x.PhotoCount));
                    before = keys;
                    pendingRepair = null;
                    pendingReads = gaps = idle = 0;
                    history.Progress(false);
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
                        if (!f.Top) await history.Move(adapter,thread, nearAnchor && adapter is IPositionHint ? "careful" : "older", ct);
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
                        await history.Move(adapter,thread, onNewerSide ? "careful" : "backtrack", ct);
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
                        reviewEdge = false;
                        postCutoffRendering = false;
                        before = [];
                        anchor = cp.Previous;
                        signature = "";
                        snapshotTip = null;
                        idle = gaps = continuous = nudges = 0;
                        Report(Stage.RECOVERING, "Finding the saved boundary. Count frozen.");
                        await history.Move(adapter,thread, "latest", ct);
                    }
                    else
                    {
                        Report(Stage.RECOVERING, "Rechecking overlap");
                        if (gaps == 2) await history.Move(adapter,thread, "backtrack", ct);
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
                                // Outside either visible end we cannot prove membership.
                                // Retry the range without making speculative IDs permanent.
                                cp = cp with { Review = [] };
                                return Finish(Stage.STALLED, "Unverified message inside saved history");
                            }
                            unresolved = (unresolved ?? []).Concat(keys[low..(high+1)].Where(k => !(known?.Contains(k) ?? store.Has(cp.Id,k)))).Distinct().ToArray();
                            Report(Stage.RECOVERING, "Reacquiring displaced edge");
                            if (seekRetry >= 2) await history.Move(adapter,thread, "backtrack", ct);
                            await control.Wait(control.Interval + 350, ct);
                            continue;
                        }
                        if (unresolved != null)
                        {
                            if (at < 0 && ++seekRetry <= 6 && !f.Top)
                            {
                                Report(Stage.RECOVERING, "Approaching the saved edge in small steps");
                                await history.Move(adapter,thread, "careful", ct);
                                await control.Wait(control.Interval, ct);
                                continue;
                            }
                            if (at < 0 || !unresolved.All(k => keys.Take(at).Contains(k)))
                            {
                                cp = cp with { Review=[] };
                                return Finish(Stage.STALLED, "Unresolved history gap");
                            }
                            unresolved = null;
                            seekRetry = 0;
                        }
                    }
                    bool boundary=at>=0 && (!incremental || at+1>=Math.Min(3,anchor.Length));
                    // Staged rows can leave the DOM on the next move. Validate
                    // each view before accepting any new rows or richer media.
                    int firstNew=Math.Max(0,at+1);
                    void StageUpdate()
                    {
                        foreach(var row in rows.Skip(match.Take))
                            if(stagedIndex.TryGetValue(row.Key,out int index))
                                additions[index]=MessageIdentityEngine.Merge([additions[index],row]);
                        for(int i=match.Take-1;i>=firstNew;i--)
                        {
                            if(!stagedIndex.TryAdd(keys[i],additions.Count))
                                throw new CoverageException("Repeated update ID");
                            additions.Add(rows[i]);
                        }
                    }
                    if(incremental && additions.Count+Math.Max(0,match.Take-firstNew)>50000)
                        return Finish(Stage.STALLED,"Large update. Use a full recount.");
                    if(incremental && !boundary)
                    {
                        if(at<0 && store.AnyKnown(cp.Id,keys))
                            return Finish(Stage.STALLED,"Original update boundary missing. Saved count preserved.");
                        if(!await ReadyToSave())
                        {
                            if(before.Length==0) ready=false;
                            continue;
                        }
                        StageUpdate();
                    }
                    if (boundary)
                    {
                        var savedSegment = incremental ? anchor.TakeLast(Math.Min(3, anchor.Length)).ToArray() : anchor.Take(Math.Min(anchor.Length, keys.Length - at)).ToArray();
                        int from = incremental ? at - savedSegment.Length + 1 : at;
                        int minAnchor = !incremental && reviewEdge && at == keys.Length - 1 ? 1 : Math.Min(2, anchor.Length);
                        if (savedSegment.Length < minAnchor || from < 0 || !keys.Skip(from).Take(savedSegment.Length).SequenceEqual(savedSegment) || !store.AllKnown(cp.Id, savedSegment)) return Finish(Stage.STALLED, "Boundary mismatch. Use full recount.");
                        var changed = rows.Skip(from).Take(savedSegment.Length)
                            .Select(x => (Row: x, Reason: store.Disagreement(cp.Id, x, cp.Mode == "Hybrid",cp.ParticipantScope,cp.Protocol)))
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
                            if(!await ReadyToSave())
                            {
                                if(incremental && before.Length==0) ready=false;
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
                            // Run potentially large SQLite checks before the last
                            // guard. A rejected read must leave staging untouched.
                            var updateKeys=stagedIndex.Keys.Concat(keys.Skip(firstNew).Take(Math.Max(0,match.Take-firstNew))).ToArray();
                            if (cp.Rendering != null && (confirmed.Length == 0 ||
                                confirmed.Except(updateKeys).Any(k => !store.Has(cp.Id,k))))
                                return Finish(Stage.STALLED,"Unverified update rows");
                            if (store.AnyKnown(cp.Id,updateKeys))
                                return Finish(Stage.STALLED, "Unexpected old message after the update boundary.");
                            if(!await ReadyToSave())
                            {
                                if(before.Length==0) ready=false;
                                continue;
                            }
                            StageUpdate();
                            // Windows arrived newest first, each in oldest-first row order.
                            additions.Reverse();
                            // A narrow initial window must not shrink the verified tip.
                            if(additions.Count==0) latest=anchor;
                            else if(latest.Length<Math.Min(3,anchor.Length))
                                latest=anchor.Concat(additions.Select(row=>row.Key)).TakeLast(3).ToArray();
                            cp = store.Commit(cp with { State = "PROCESSING_MESSAGES", UpdatedOnly = true }, additions,
                                cp.Previous, names, ct, latest, confirmed, verifiedOrder:[anchor[^1],..additions.Select(x=>x.Key)]);
                            return Finish(Stage.COMPLETED, "New records added. Older edits and deletions were not rechecked.");
                        }
                        if (store.AnyKnown(cp.Id, keys[..at]))
                            return Finish(Stage.STALLED, "Reordered history. Saved count preserved.");
                        // Only saved records can be used as future recovery anchors.
                        keys = keys[..(at + savedSegment.Length)];
                        if(!await ReadyToSave()) continue;
                        seeking = false;
                        reviewEdge = false;
                        cp = store.Commit(cp, rows[..at], keys, names, ct, confirmed: confirmed);
                        if (at > 0) { history.Progress(true); restarts = 0; }
                    }
                    else Report(Stage.RECOVERING, "Seeking saved boundary without adding records");
                }
                else if (match.Take > 0)
                {
                    if (store.AnyKnown(cp.Id, keys[..match.Take]))
                        return Finish(Stage.STALLED, "Repeated history before the boundary.");
                    if(!await ReadyToSave())
                    {
                        if(cp.Latest.Length==0) ready=false;
                        continue;
                    }
                    cp = store.Commit(cp, rows[..match.Take], keys, names, ct, cp.Latest.Length == 0 ? latest : null, confirmed);
                    history.Progress(match.Shared>0);
                    // Limit retries per saved edge, not per multi-hour conversation.
                    knownSkips = restarts = 0;
                    Report(Stage.PROCESSING_MESSAGES, "Saved overlapping batch", match.Take);
                }
                if (cp.Rendering == null)
                {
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
                    if (!seeking && !incremental) priorRoles = rows.Take(keys.Length).ToDictionary(x => x.Key, x => (x.Role, x.Event, x.Kind, x.Sender, x.PhotoCount));
                }
                // Coordinates and header text cannot establish that the rows
                // themselves stayed the same during a delayed prepend.
                var boundaryProof=f.Top && f.Evidence && !moved ? Evidence(rows[..keys.Length]) : null;
                if(match.Take>0) edgeChanges=0;
                if(boundaryProof!=null && edgeProof!=null && edgeProof!=boundaryProof && ++edgeChanges>=12)
                    return Finish(Stage.STALLED, "Earlier history unverified. Check network or secure storage.");
                stable=boundaryProof==null ? 0 : boundaryProof==edgeProof ? stable+1 : 1;
                edgeProof=boundaryProof;
                if(stable==5)
                {
                    Report(Stage.LOADING_HISTORY,"Rechecking the oldest loaded messages.");
                    await control.Wait(history.EdgeDelay,ct);
                    continue;
                }
                if (stable >= 6)
                {
                    if (seeking || incremental) return Finish(Stage.STALLED, "Boundary not found. Use full recount.");
                    if (cp.Total == 0 || cp.Ambiguous || !cp.Balanced) return Finish(Stage.PARTIALLY_COMPLETED, "Boundary reached with uncertain identities.");
                    if(!await ReadyToSave()) continue;
                    return Finish(Stage.COMPLETED, "Accessible boundary verified. Unavailable history remains outside coverage.");
                }
                if (match.Take > 0) { localTries = nudges = 0; triedHint = false; }
                if (f.Top && !f.Evidence && idle >= 5 && nudges < 3)
                {
                    // Re-enter the loading threshold after delayed layout changes.
                    nudges++;
                    await history.Move(adapter,thread, "backtrack", ct);
                    await control.Wait(450 * nudges, ct);
                    await history.Move(adapter,thread, "older", ct);
                    idle = 0;
                }
                // Layout changes can keep idle at zero even though no new
                // identity arrived. They must not bypass the bounded wait.
                if (stable==0 && continuous>=18)
                {
                    if(!f.Top && continuous%5==0)
                        await history.Move(adapter,thread,"careful",ct);
                    await history.Wait(HistoryBlock.Loading,ct);
                    continue;
                }
                if (!f.Top && match.Take == 0) await history.Move(adapter,thread, seeking && nearAnchor && adapter is IPositionHint ? "careful" : "older", ct);
                Report(Stage.LOADING_HISTORY, f.Top ? "Verifying beginning" : "Reading older history");
                control.ObserveClean(!history.Careful && !seeking && !incremental && cp.Awaiting == 0 &&
                    match.Shared >= 3 && gaps == 0 && !triedHint && localTries == 0 && !f.Top);
                if (!f.Top && idle <= 1 && control.Settle != null)
                    await control.Settle(control.Interval, ct);
                else await control.Wait(Math.Min(3500, control.Interval + idle * 180), ct);
            }
        }
        catch (HistoryInterrupted error)
        {
            history.Interrupt(error.Reason);
            return Finish(Stage.STALLED,error.Reason==HistoryBlock.Loading ?
                "Message still loading. Resume this scan." : HistoryLoading.Describe(error.Reason));
        }
        catch (OperationCanceledException) { return Finish(Stage.CANCELLED, "Stopped and saved"); }
        catch (CoverageException) { return Finish(Stage.STALLED, "Thread or layout changed"); }
        catch (Exception) { return Finish(Stage.FAILED, "Interrupted. Reopen the thread and verify the saved boundary."); }
    }
}
