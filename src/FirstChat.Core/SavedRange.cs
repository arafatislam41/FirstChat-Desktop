namespace FirstChat;

// Compare the closed interval [oldest saved ID, original cutoff]. Never use
// scroll coordinates, elapsed time or a second running count as evidence.
internal sealed class SavedRange(IConversationAdapter source, Store original, Checkpoint saved, ScanControl control, HistoryLoading history)
{
    internal sealed record Result(Item[] Additions, string[] Edge, string[] Tip, Item[] Corrections, string[]? Order, bool Probed = false);
    sealed record Claim(string Right, Item[] Items, string Signature, int Reads);
    sealed record Witness(string? Left, string? Right, int Role, string? Sender, string Kind, int Photos);
    readonly Dictionary<string,Witness> witnesses = new();
    readonly Dictionary<(string Left,string Right),int> links = new();
    readonly Dictionary<string,(Item Row,int Reads)> candidates = new();
    readonly Dictionary<string,(Item Row,int Reads)> corrections = new();
    readonly HashSet<string> pending = new(saved.Pending ?? []);
    readonly Dictionary<string,Item> pendingRows = new();
    readonly HashSet<string> earlierSeen = new(), laterSeen = new();
    readonly HashSet<string> earlierCommitted = new(), earlierCurrent = new();
    readonly Dictionary<string,int> earlierRun = new();
    readonly HashSet<string> laterCommitted = new(), laterCurrent = new();
    readonly Dictionary<string,int> laterRun = new();
    readonly HashSet<string> durable = new(saved.Review ?? []);
    readonly Dictionary<string,(int Role,string Who,bool Event,string Kind,int Photos)> expected = original.SavedIdentities(saved.Id);
    internal RenderGap[]? Outstanding { get; private set; } = saved.Rendering;
    bool IsEarlier(string key) => earlierCommitted.Contains(key) || earlierCurrent.Contains(key);
    bool IsLater(string key) => laterCommitted.Contains(key) || laterCurrent.Contains(key);
    void CommitEdges()
    {
        earlierCommitted.UnionWith(earlierCurrent);
        earlierCurrent.Clear();
        earlierRun.Clear();
        laterCommitted.UnionWith(laterCurrent);
        laterCurrent.Clear();
        laterRun.Clear();
    }
    void ResetCurrentEdges(bool clearLaterCommitted = false, bool clearEarlierCommitted = false)
    {
        earlierCurrent.Clear();
        earlierRun.Clear();
        laterCurrent.Clear();
        laterRun.Clear();
        if(clearEarlierCommitted) earlierCommitted.Clear();
        if(clearLaterCommitted) laterCommitted.Clear();
    }
    static void RecordEdge(string[] edge,bool atBoundary,HashSet<string> committed,HashSet<string> current,Dictionary<string,int> run)
    {
        var seen=edge.ToHashSet();
        if(atBoundary) committed.IntersectWith(seen);
        foreach(var k in run.Keys.Where(k=>!seen.Contains(k)).ToArray())
        {
            run.Remove(k);
            current.Remove(k);
        }
        foreach(var k in seen)
        {
            int count=run.GetValueOrDefault(k)+1;
            run[k]=count;
            if(count>=2) current.Add(k);
        }
    }
    bool InteriorKey(string key) => expected.ContainsKey(key) || durable.Contains(key) || pending.Contains(key);
    bool InsideHistory(RenderGap gap) => gap.Id!=oldest && gap.Id!=newest &&
        gap.Left!=null && gap.Left!=newest && gap.Right!=null && gap.Right!=oldest &&
        InteriorKey(gap.Left) && InteriorKey(gap.Right);
    // Only a view containing the old endpoint can place a clipped gap on
    // its older side. In that case the ordinary prepend must still prove it.
    bool BeforeRange(RenderGap gap) => gap.Unplaced &&
        (gap.Left!=null && IsEarlier(gap.Left) || gap.Id!=null && IsEarlier(gap.Id));
    bool AfterRange(RenderGap gap) => gap.Unplaced &&
        (gap.Left!=null && IsLater(gap.Left) || gap.Id!=null && IsLater(gap.Id)) &&
        (gap.Right==null || !InteriorKey(gap.Right) && !required.Contains(gap.Right) && !IsEarlier(gap.Right)) &&
        (gap.Id==null || !InteriorKey(gap.Id) && !required.Contains(gap.Id) && !IsEarlier(gap.Id)) &&
        (gap.Replacement==null || !InteriorKey(gap.Replacement) && !required.Contains(gap.Replacement) && !IsEarlier(gap.Replacement));
    bool VerifyInRange(RenderGap gap) => gap.Unplaced
        ? !BeforeRange(gap) && !AfterRange(gap)
        : InsideHistory(gap);
    // Propagate membership from each side independently. Adjacent slots may
    // name one another even though neither has mounted. Their order in the
    // input array is immaterial. The final proof still checks every tuple.
    void PreserveNeighbours(RenderGap[] slots,string[] keys)
    {
        if(slots.Length>256) throw new CoverageException("Too many loading slots");
        int low=Array.IndexOf(keys,oldest), high=Array.IndexOf(keys,newest);
        int first=Array.FindIndex(keys,InteriorKey), last=Array.FindLastIndex(keys,InteriorKey);
        bool walking=high>=0 || next.Count>0 && (first>=0 || keys.Any(witnesses.ContainsKey));
        if(first<0 && !walking) return;
        int start=low>=0?low:walking?0:first, end=high>=0?high:walking?keys.Length-1:last;
        // Follow unmounted adjacent slots out to their nearest visible root.
        // A repeated ID cannot supply two different neighbours.
        var chain=new Dictionary<string,RenderGap>();
        foreach(var g in slots)
        {
            if(g.Id==null) continue;
            if(chain.TryGetValue(g.Id,out var prior) && (prior.Left!=g.Left || prior.Right!=g.Right))
                throw new CoverageException("Conflicting loading neighbours");
            chain[g.Id]=g;
        }
        int Root(string? key,bool leftward)
        {
            int steps=0;
            while(key!=null)
            {
                int position=Array.IndexOf(keys,key);
                if(position>=0) return position;
                if(!chain.TryGetValue(key,out var adjacent)) break;
                if(++steps>chain.Count) throw new CoverageException("Cyclic loading neighbours");
                key=leftward ? adjacent.Left : adjacent.Right;
            }
            return -1;
        }
        // Even while an endpoint is unmounted, its slot bounds the range.
        // Another gap on the far side of that slot must stay outside too.
        foreach(var slot in slots)
        {
            if(low<0 && slot.Id==oldest && slot.Left!=null)
                start=Math.Max(start,Root(slot.Left,true)+1);
            if(high<0 && slot.Id==newest && slot.Right!=null)
            {
                int outside=Root(slot.Right,false);
                if(outside>=0) end=Math.Min(end,outside-1);
            }
        }
        if(start<0 || end<start) return;
        var left=new HashSet<string>();
        var right=new HashSet<string>();
        if(high<0 && next.ContainsKey(newest)) right.Add(newest);
        // The leading slot has no mounted predecessor. Allow its ID to
        // connect a chain, but never infer which side of the oldest ID it is on.
        bool leftClip=low<0 && !chain.ContainsKey(oldest);
        if(leftClip)
            foreach(var slot in slots)
                if(slot.Left==null && slot.Id!=null && slot.Id!=newest && !laterSeen.Contains(slot.Id))
                    left.Add(slot.Id);
        for(int i=start;i<=end;i++)
        {
            if(earlierSeen.Contains(keys[i]) || laterSeen.Contains(keys[i])) continue;
            if(keys[i]!=newest) left.Add(keys[i]);
            if(keys[i]!=oldest) right.Add(keys[i]);
        }
        bool changed;
        do
        {
            changed=false;
            foreach(var slot in slots)
            {
                if(slot.Id==null || slot.Id==oldest || slot.Id==newest || slot.Left==null || slot.Right==null) continue;
                if(left.Contains(slot.Left)) changed|=left.Add(slot.Id);
                if(right.Contains(slot.Right)) changed|=right.Add(slot.Id);
            }
        } while(changed);
        for(int index=0;index<slots.Length;index++)
        {
            var gap=slots[index];
            if(leftClip && gap.Left==null && gap.Id!=null && left.Contains(gap.Id) &&
               gap.Right!=null && right.Contains(gap.Right))
            {
                slots[index]=gap with {Unplaced=true};
                continue;
            }
            // A missing endpoint is already mandatory. Its outside neighbour
            // cannot be required to occur inside the saved interval.
            if(gap.Id==oldest || gap.Id==newest || gap.Left==null || gap.Right==null ||
                !left.Contains(gap.Left) || !right.Contains(gap.Right)) continue;
            int from=Root(gap.Left,true), to=Root(gap.Right,false);
            if(low<0 && (first<0 || from<first) || high<0 && (last<0 || from>last || to<0 || to>last))
            {
                slots[index]=gap with {Unplaced=true};
                continue;
            }
            foreach(string key in new[]{gap.Left,gap.Right})
                if(!expected.ContainsKey(key) && durable.Add(key)) required.Add(key);
        }
        if(required.Count>2048) throw new CoverageException("Too many unverified neighbours");
    }
    readonly HashSet<string> required = new(saved.Review ?? []);
    readonly Dictionary<string,Claim> claims = new();
    readonly Dictionary<string,HashSet<string>> next = new();
    readonly string oldest = saved.Previous[0], newest = saved.Latest[^1];
    bool conflict;
    public ReviewSummary Summary => new(next.Count,expected.Count,required.Count,reason);
    ReviewStop reason=ReviewStop.Interrupted;
    Result? Stop(ReviewStop why)
    {
        reason=why;
        return null;
    }
    public static string Describe(ReviewStop why) => why switch
    {
        ReviewStop.Missing => "Some saved messages are unavailable. The original total was preserved.",
        ReviewStop.Order => "Saved order could not be proven. Keep this result and recount separately.",
        ReviewStop.Conflict => "Message evidence conflicts. The original total was preserved.",
        ReviewStop.Sender => "Sender or event changed. Keep this result and recount separately.",
        ReviewStop.Unconfirmed => "Message or media needs more evidence. Recheck this scan.",
        ReviewStop.Disappeared => "An unexpected ID disappeared. Verify again before continuing.",
        ReviewStop.Loading => "Message still loading. Resume this scan.",
        ReviewStop.Overlap => "Could not validate the saved range. Retry in the original chat.",
        _ => "Saved history differs. Retry this scan or run a separate recount."
    };
    bool Matches(Item row)
    {
        if (!expected.TryGetValue(row.Key,out var prior)) return true;
        string who = row.Role switch { 0 => "unknown", 1 => "self", _ => row.Sender! };
        return (prior.Role,prior.Who,prior.Event) == (row.Role, Token.Hash((saved.ParticipantScope ?? saved.Id)+":"+who), row.Event);
    }

    // Virtualized windows sometimes lose the first row but still share a
    // stretch of the same timeline. Retain every observed precedence. A
    // missing link, a cycle or multiple valid orders cannot certify the range.
    Dictionary<string,int>? UniqueOrder(Dictionary<string,HashSet<string>> next)
    {
        var degree=next.Keys.ToDictionary(k=>k,_=>0);
        foreach(var following in next.Values)
            foreach(var key in following) degree[key]++;
        var ready=new Queue<string>(degree.Where(p=>p.Value==0).Select(p=>p.Key));
        var rank=new Dictionary<string,int>();
        while(ready.Count==1)
        {
            var key=ready.Dequeue();
            rank.Add(key,rank.Count);
            foreach(var other in next[key])
                if(--degree[other]==0) ready.Enqueue(other);
        }
        if(rank.Count!=expected.Count || rank[oldest]!=0 || rank[newest]!=rank.Count-1) return null;
        string[][] windows=[saved.Previous,saved.Latest,..saved.Anchors ?? []];
        foreach(var window in windows)
        {
            int previous=-1;
            foreach(var key in window)
            {
                if(!rank.TryGetValue(key,out int position) || position<=previous) return null;
                previous=position;
            }
        }
        return rank;
    }

    // A run of extras may be wider than the viewport. Join clipped views
    // only along a single chain with both directions and every edge repeated.
    // A simultaneous view of the endpoints with no extras contradicts it.
    bool JoinClippedViews(Dictionary<string,Claim> claims,Dictionary<string,HashSet<string>> next)
    {
        var covered=claims.Values.SelectMany(c=>c.Items.Select(item=>item.Key)).ToHashSet();
        foreach(var id in required)
        {
            if(covered.Contains(id)) continue;
            string left=id,right=id;
            var visited=new HashSet<string>();
            while(!expected.ContainsKey(left))
            {
                if(!visited.Add(left) || !witnesses.TryGetValue(left,out var probe) || probe.Left==null) return false;
                right=left;
                left=probe.Left;
            }
            if(claims.ContainsKey(left) || !next.ContainsKey(left)) return false;
            var cluster=new List<Item>();
            string cursor=left;
            while(!expected.ContainsKey(right))
            {
                if(!covered.Add(right) || !witnesses.TryGetValue(right,out var witness) ||
                    witness.Left!=cursor || witness.Right==null ||
                    links.GetValueOrDefault((cursor,right))<2 ||
                    !candidates.TryGetValue(right,out var candidate) || candidate.Reads<2) return false;
                cluster.Add(candidate.Row);
                cursor=right;
                right=witness.Right;
            }
            if(!covered.Contains(id) || !next.ContainsKey(right) || next[left].Contains(right) ||
                links.GetValueOrDefault((cursor,right))<2) return false;
            claims.Add(left,new(right,cluster.ToArray(),"",2));
            next[left]=[..next[left],right];
        }
        return true;
    }

    bool probeOlder;
    Result? Confirm(bool probed=false)
    {
        probeOlder=false;
        if(next.Count!=expected.Count)
            return Stop(ReviewStop.Missing);
        // Joining clipped views proposes edges. Never turn them into original
        // observations if the final WebView guard rejects the proposal.
        var claims=this.claims;
        var edges=next;
        if(required.Count>0)
        {
            claims=new(this.claims);
            edges=new(next);
            if(!JoinClippedViews(claims,edges)) return Stop(ReviewStop.Disappeared);
        }
        var rank=UniqueOrder(edges);
        if(rank==null || !original.OrderMatches(saved,rank,out bool complete))
            return Stop(ReviewStop.Order);
        var additions=new Dictionary<string,Item>();
        foreach(var (left,claim) in claims)
        {
            if(claim.Reads<2 || rank[claim.Right]!=rank[left]+1)
                return Stop(ReviewStop.Unconfirmed);
            foreach(var row in claim.Items)
            {
                var observed=witnesses[row.Key];
                if(observed.Kind!=row.Kind || observed.Photos>row.PhotoCount)
                    return Stop(ReviewStop.Conflict);
                if(!additions.TryAdd(row.Key,row))
                    return Stop(ReviewStop.Unconfirmed);
            }
        }
        if(!required.SetEquals(additions.Keys))
            return Stop(ReviewStop.Disappeared);

        if(corrections.Values.Any(value=>value.Reads<3))
            return Stop(ReviewStop.Unconfirmed);
        // Legacy tip snapshots may predate a recovery in an overlapping
        // window. Use only the unique, fully validated order to fill holes.
        var ordered=new string[rank.Count];
        foreach(var (key,position) in rank) ordered[position]=key;
        string[] Extend(string[] window)
        {
            var result=new List<string>();
            int end=rank[window[^1]];
            for(int i=rank[window[0]];i<=end;i++)
            {
                string key=ordered[i];
                result.Add(key);
                if(i<end && claims.TryGetValue(key,out var claim))
                    result.AddRange(claim.Items.Select(x=>x.Key));
            }
            return result.ToArray();
        }
        if(saved.Pending is {Length:>0} window)
        {
            // Stitch a smaller viewport only after proving the full order.
            // The original sender, event and minimum media evidence still apply.
            // A second confirmed late message can split a pair. Only the
            // verified additions may intervene, never another original ID.
            if(additions.Count==0 || !rank.TryGetValue(window[0],out int first) ||
                !rank.TryGetValue(window[^1],out int last) || first>=last)
                return Stop(ReviewStop.Conflict);
            var span=Extend(window);
            int matched=0;
            foreach(string key in span)
            {
                if(matched<window.Length && key==window[matched]) matched++;
                else if(!additions.ContainsKey(key) || pending.Contains(key))
                    return Stop(ReviewStop.Conflict);
            }
            if(matched!=window.Length ||
                !window.All(pendingRows.ContainsKey) ||
                !Counter.Compatible(saved,window.Select(key=>pendingRows[key]).ToArray()))
                return Stop(ReviewStop.Conflict);
        }
        if(Outstanding?.Any(VerifyInRange)==true)
        {
            // Both sightings must be between the same saved neighbours,
            // even if they were seen on different pages or before a restart.
            var proven=Extend([oldest,newest]);
            var missing=Outstanding.Where(g=>VerifyInRange(g) && g.Locate(proven)<0).ToArray();
            if(missing.Length>0)
            {
                // An unresolved left clip can lie just above the saved edge.
                // Only look beyond it after verifying the entire saved order.
                probeOlder=missing.All(g=>g.Unplaced && (g.Left==null || !proven.Contains(g.Left))) &&
                    missing.Any(g=>g.Right!=null && proven.Contains(g.Right));
                return Stop(ReviewStop.Loading);
            }
        }
        string[]? OrderToSave()
        {
            if(additions.Count==0) return null;
            // A legacy/partial chain needs a complete baseline once. When all
            // original pairs are already proven, only split pairs need writing.
            if(!complete) return Extend([oldest,newest]);
            var delta=new List<string>();
            foreach(var (left,claim) in claims.OrderBy(c=>rank[c.Key]))
            {
                if(delta.Count==0 || delta[^1]!=left) delta.Add(left);
                delta.AddRange(claim.Items.Select(row=>row.Key));
                delta.Add(claim.Right);
            }
            return delta.ToArray();
        }
        return new(additions.Values.ToArray(),Extend(saved.Previous),Extend(saved.Latest),
            corrections.Values.Select(value=>value.Row).ToArray(),OrderToSave(),probed);
    }

    // Corrections are staged until the whole range passes. A preview cannot
    // downgrade an already verified player or shrink an album.
    bool CheckMedia(Item row)
    {
        var prior=expected[row.Key];
        if(prior.Event)
        {
            if(prior.Kind!=row.Kind) conflict=true;
            return false;
        }
        bool pending=corrections.TryGetValue(row.Key,out var change);
        var kind=pending ? change.Row.Kind : prior.Kind;
        int photos=pending ? change.Row.PhotoCount : prior.Photos;
        if(kind==row.Kind && !(kind=="photo" && saved.Protocol>=5 && row.PhotoCount>photos))
        {
            if(!pending || change.Reads>=3) return false;
            if(kind=="photo" && row.PhotoCount<photos) return true;
            corrections[row.Key]=(change.Row,change.Reads+1);
            return change.Reads+1<3;
        }
        if(kind!=row.Kind && !MessageIdentityEngine.Promotion(kind,row.Kind))
        {
            if(!MessageIdentityEngine.Promotion(row.Kind,kind)) conflict=true;
            return pending && change.Reads<3;
        }
        if(row.Role==0) { conflict=true; return false; }
        corrections[row.Key]=(row,1);
        return true;
    }

    bool Observe(Item[] rows, string[] keys)
    {
        bool repeat=false;
        int left=-1, last=Array.FindLastIndex(keys,expected.ContainsKey);
        // A new neighbour may split a known pair. The old neighbour must
        // still be visible on the same side, otherwise the move is ambiguous.
        bool Moved(string? prior,string? current,int position,bool before)
        {
            if(prior==null || current==null || prior==current) return false;
            int old=Array.IndexOf(keys,prior);
            return expected.ContainsKey(current) || old<0 || (before ? old>=position : old<=position);
        }
        for(int i=0;i<keys.Length;i++)
        {
            string key=keys[i];
            if(pending.Contains(key))
            {
                // A clipped text preview must not erase an observed player.
                // Merge rejects changes of sender, event or incompatible media.
                try
                {
                    pendingRows[key]=pendingRows.TryGetValue(key,out var priorRow)
                        ? MessageIdentityEngine.Merge([priorRow,rows[i]]) : rows[i];
                }
                catch(CoverageException) { conflict=true; return false; }
            }
            if(i>0 && (!expected.ContainsKey(key) || !expected.ContainsKey(keys[i-1])))
            {
                var pair=(keys[i-1],key);
                int sightings=links.GetValueOrDefault(pair)+1;
                links[pair]=sightings;
                repeat |= sightings<2;
            }
            if(!expected.ContainsKey(key))
            {
                required.Add(key);
                if(left>=0 && i<last) durable.Add(key);
                if(required.Count>2048) throw new CoverageException("Too many unverified IDs");
                // A clipped window cannot confirm a candidate, but its visible
                // neighbour and sender can contradict an earlier complete view.
                var row=rows[i];
                string? prev=i==0 ? null : keys[i-1];
                string? following=i+1==keys.Length ? null : keys[i+1];
                string? sender=row.Role==2 ? row.Sender : null;
                string kind=row.Kind;
                int photos=row.PhotoCount;
                if(witnesses.TryGetValue(key,out var prior))
                {
                    if(prior.Role!=row.Role || prior.Sender!=sender ||
                        Moved(prior.Left,prev,i,true) || Moved(prior.Right,following,i,false))
                        conflict=true;
                    // Retain the richest compatible observation. A clipped
                    // preview cannot downgrade a player or confirm more photos.
                    if(prior.Kind!=kind)
                    {
                        if(MessageIdentityEngine.Promotion(kind,prior.Kind)) kind=prior.Kind;
                        else if(!MessageIdentityEngine.Promotion(prior.Kind,kind)) conflict=true;
                    }
                    photos=Math.Max(photos,prior.Photos);
                    prev??=prior.Left;
                    following??=prior.Right;
                }
                witnesses[key]=new(prev,following,row.Role,sender,kind,photos);
                if(row.Kind==kind && row.PhotoCount==photos)
                {
                    var count=candidates.TryGetValue(key,out var lastRead) &&
                        lastRead.Row.Kind==kind && lastRead.Row.PhotoCount==photos ? lastRead.Reads+1 : 1;
                    candidates[key]=(row,count);
                    repeat |= count<2;
                }
                else if(!candidates.TryGetValue(key,out var priorCandidate) ||
                    priorCandidate.Row.Kind!=kind || priorCandidate.Row.PhotoCount!=photos || priorCandidate.Reads<2)
                {
                    candidates.Remove(key);
                    repeat=true;
                }
                continue;
            }
            repeat |= CheckMedia(rows[i]);
            if(!next.ContainsKey(key)) next[key]=[];
            if(left>=0)
            {
                var from=keys[left];
                next[from].Add(key);
                // Missing either endpoint is inconclusive. When both endpoints
                // remain mounted, a vanished/reordered candidate voids this run.
                claims.TryGetValue(from,out var old);
                if(old!=null && old.Right==key)
                {
                    int cursor=left;
                    foreach(var item in old.Items)
                    {
                        cursor=Array.IndexOf(keys,item.Key,cursor+1);
                        if(cursor<0 || cursor>=i) { conflict=true; break; }
                    }
                }
                if(left+1<i)
                {
                    if(old!=null && old.Right!=key) conflict=true;
                    var batch=rows[(left+1)..i];
                    string signature=Token.Hash(string.Join('|',batch.Select(row=>
                        row.Key+Token.Hash(row.Sender??"")+row.Role+row.Kind+row.PhotoCount)));
                    int reads=old!=null && old.Right==key && old.Signature==signature
                        ? old.Reads+1 : 1;
                    claims[from]=new(key,batch,signature,reads);
                    repeat |= reads<2;
                }
            }
            left=i;
        }
        return repeat;
    }

    public async Task<Result?> Verify(CancellationToken ct,Action<int,int,string[]> report)
    {
        if(!expected.ContainsKey(newest) || !expected.ContainsKey(oldest) || !original.MatchesTotals(saved))
            return null;
        bool positioned=false, checkedJump=false;
        int attempts=0, retries=0, idle=0, backtracks=0, endReads=0, extraReads=0, bottomReads=0;
        int olderProbes=0;
        var gaps=new HashSet<RenderGap>();
        int pauseSequence=control.PauseSequence;
        string? lastEnd=null;
        var recheckExtras=new HashSet<string>();
        async Task<bool> Retry()
        {
            if(++retries>20) return false;
            await control.Wait(Math.Min(1200,150*retries),ct);
            return true;
        }
        while(true)
        {
            await control.Wait(0,ct);
            if(pauseSequence!=control.PauseSequence)
            {
                endReads=0;
                lastEnd=null;
                ResetCurrentEdges();
                pauseSequence=control.PauseSequence;
            }
            Frame f;
            try { f=await source.ObserveAsync(saved.Thread,ct); }
            catch(Exception e) when(e is CoverageException or TimeoutException or System.Runtime.InteropServices.COMException)
            {
                if(!await Retry()) return null;
                continue;
            }
            if(f.Route!=saved.Thread || f.Lost) return null;
            if(f.CallActive || f.Block!=HistoryBlock.None || control.Paused)
            {
                endReads=0;
                lastEnd=null;
                ResetCurrentEdges();
                if(!control.Paused) await history.Wait(f.CallActive ? HistoryBlock.Call : f.Block,ct);
                continue;
            }
            history.ClearReason();
            RenderGap[]? bounded=null;
            if(f.Gaps is {Length:>0})
                f=f.ExcludeLaterGaps(newest,k=>expected.ContainsKey(k) || required.Contains(k) || pending.Contains(k) ||
                    Outstanding?.Any(g=>g.Id==k || g.Replacement==k)==true);
            if(f.Gaps is {Length:>0})
            {
                var mounted=f.Rows.Where(row=>row.Stable).Select(row=>row.Key).ToArray();
                var slots=f.Gaps.Select(g=>g.AsKeys()).ToArray();
                gaps.UnionWith(slots);
                // On a verified walk from the cutoff, a keyed right clip can
                // use that cutoff as an upper bound, never as an adjacent ID.
                // Keep the mounted tuple for local waits so that recovering
                // this view does not require remounting a distant cutoff.
                bool rightClip=next.Count>0 && !mounted.Contains(newest) && !slots.Any(s=>s.Id==newest);
                bounded=slots.Select(slot=>rightClip && slot.Right==null && slot.Id!=null && !laterSeen.Contains(slot.Id)
                    ? slot with {Right=newest} : slot).ToArray();
                PreserveNeighbours(bounded,mounted);
                for(int i=0;i<bounded.Length;i++)
                    if(bounded[i].Unplaced && slots[i].Right==null)
                        bounded[i]=slots[i] with {Unplaced=true};
            }
            if(gaps.Count>256) return Stop(ReviewStop.Loading);
            if(gaps.Count>0)
            {
                var held=(Outstanding ?? []).Union((bounded ?? []).Where(g=>g.Unplaced || InsideHistory(g))).ToArray();
                if(held.Length>256) return Stop(ReviewStop.Loading);
                if(held.Length>(Outstanding?.Length ?? 0))
                {
                    Outstanding=held;
                    report(next.Count,expected.Count,durable.ToArray());
                    ct.ThrowIfCancellationRequested();
                }
            }
            if(f.Busy || f.Gaps is {Length:>0} || f.Rows.Length==0 || f.Rows.Any(x=>!x.Event && !x.Stable))
            {
                endReads=0;
                lastEnd=null;
                ResetCurrentEdges();
                await history.Wait(HistoryBlock.Loading,ct);
                continue;
            }
            Item[] rows;
            try { rows=MessageIdentityEngine.MergeWindow(f.Rows.Where(x=>x.Stable).ToArray()); }
            catch(CoverageException) { return Stop(ReviewStop.Conflict); }
            if(rows.Length==0)
            {
                if(!await Retry()) return Stop(ReviewStop.Loading);
                continue;
            }
            var keys=rows.Select(x=>x.Key).ToArray();
            int high=Array.IndexOf(keys,newest), low=Array.IndexOf(keys,oldest);
            bool beforeCutoff=next.Count==0 && high<0 && !keys.Any(InteriorKey);
            HashSet<RenderGap>? observedSlots=null;
            foreach(var trio in f.Transient ?? [])
            {
                if(trio.Length!=3 || trio.Any(string.IsNullOrEmpty)) return null;
                var gap=new RenderGap(trio[0],trio[1],trio[2]).AsKeys();
                int left=Array.IndexOf(keys,gap.Left),right=Array.IndexOf(keys,gap.Right);
                if(left<0 || right<=left || gap.Locate(keys)>=0) continue;
                if((high>=0 && left>=high || beforeCutoff) &&
                    !InteriorKey(gap.Id!) && !required.Contains(gap.Id!) &&
                    Outstanding?.Any(g=>g.Id==gap.Id || g.Replacement==gap.Id)!=true) continue;
                RenderGap[] transient=[gap];
                PreserveNeighbours(transient,keys);
                gap=transient[0];
                if(!next.ContainsKey(gap.Id!)) gaps.Add(gap);
                if(!gap.Unplaced && !InsideHistory(gap)) continue;
                // Save these immediately, before waiting for the old row.
                // Otherwise an interruption could silently waive one of the IDs.
                observedSlots??=new(Outstanding ?? []);
                if(right==left+1) observedSlots.Add(gap);
                for(int i=left+1;i<right;i++)
                {
                    observedSlots.Add(gap with {Replacement=keys[i]});
                    if(observedSlots.Count>256) return Stop(ReviewStop.Loading);
                }
            }
            if(observedSlots!=null && observedSlots.Count!=(Outstanding?.Length ?? 0))
            {
                if(observedSlots.Count>256) return Stop(ReviewStop.Loading);
                Outstanding=observedSlots.ToArray();
                report(next.Count,expected.Count,durable.ToArray());
                ct.ThrowIfCancellationRequested();
            }
            if(gaps.Any(g=>g.Locate(keys)<0))
            {
                endReads=0;
                lastEnd=null;
                ResetCurrentEdges();
                await history.Wait(HistoryBlock.Loading,ct);
                continue;
            }
            gaps.Clear();
            if(next.Count==0 && high<0)
            {
                // Even a navigation frame can expose a bracketed discrepancy
                // before the cutoff mounts. Do not lose it on the next frame.
                int first=Array.FindIndex(keys,InteriorKey);
                int last=Array.FindLastIndex(keys,InteriorKey);
                if(first>=0 && last>first)
                {
                    foreach(string key in keys[first..last])
                        if(!expected.ContainsKey(key) && durable.Add(key)) required.Add(key);
                    if(required.Count>2048) return Stop(ReviewStop.Unconfirmed);
                    report(0,expected.Count,durable.ToArray());
                }
                // At a cold bottom, seeing older saved rows without the
                // cutoff is evidence to wait. A completely newer window
                // can instead displace the cutoff and require a short seek.
                if((f.Top || first>=0) && (f.Bottom || positioned))
                {
                    await history.Wait(HistoryBlock.Loading,ct);
                    continue;
                }
                if(f.Bottom && ++bottomReads<=3)
                {
                    await control.Wait(control.Interval,ct);
                    continue;
                }
                if(++attempts>250) return null;
                CommitEdges();
                await history.Move(source,saved.Thread,!positioned && !f.Bottom ? "latest" : "older",ct);
                positioned=true;
                retries=0;
                await control.Wait(control.Interval,ct);
                continue;
            }
            int start=Math.Max(0,low), end=high<0 ? keys.Length : high+1;
            if(start>=end) return Stop(ReviewStop.Order);
            // Only a visible cutoff proves an arrival outside the snapshot.
            // Keep this evidence local when virtualization hides the cutoff.
            bool Inside(string key)=>expected.ContainsKey(key) || durable.Contains(key);
            if(keys[..start].Any(Inside) || keys[end..].Any(Inside)) return Stop(ReviewStop.Conflict);
            if(low>=0)
            {
                earlierSeen.UnionWith(keys[..low]);
                RecordEdge(keys[..low],f.Top,earlierCommitted,earlierCurrent,earlierRun);
            }
            if(high>=0)
            {
                laterSeen.UnionWith(keys[end..]);
                RecordEdge(keys[end..],f.Bottom,laterCommitted,laterCurrent,laterRun);
            }
            if(low<0) while(start<end && earlierSeen.Contains(keys[start])) start++;
            if(high<0) while(end>start && laterSeen.Contains(keys[end-1])) end--;
            rows=rows[start..end];
            keys=keys[start..end];
            if(keys.Any(k=>earlierSeen.Contains(k) || laterSeen.Contains(k)))
                return Stop(ReviewStop.Conflict);
            if(next.Count>0 && !keys.Any(k=>next.ContainsKey(k) || witnesses.ContainsKey(k)))
            {
                if(++backtracks>12) return Stop(ReviewStop.Overlap);
                CommitEdges();
                await history.Move(source,saved.Thread,"backtrack",ct);
                await control.Wait(control.Interval,ct);
                continue;
            }
            if(!rows.All(Matches))
            {
                if(!await Retry()) return Stop(ReviewStop.Sender);
                continue;
            }
            foreach(var item in rows) item.Validate();
            int previous=next.Count;
            bool repeat=Observe(rows,keys);
            report(next.Count,expected.Count,durable.ToArray());
            ct.ThrowIfCancellationRequested();
            if(conflict) return Stop(ReviewStop.Conflict);
            if(next.Count>previous)
            {
                history.Progress(previous>0);
                idle=backtracks=0;
            }
            if(f.Top && low<0)
            {
                endReads=0;
                lastEnd=null;
                if(history.Expired) return Stop(ReviewStop.Loading);
                await history.Wait(HistoryBlock.Loading,ct);
                continue;
            }
            if(low>=0)
            {
                if(olderProbes==0 && next.Count==expected.Count)
                    recheckExtras.UnionWith(keys.Where(k=>!expected.ContainsKey(k)));
                var signature=Token.Hash(string.Join('|',keys));
                endReads=signature==lastEnd ? endReads+1 : 1;
                lastEnd=signature;
                // A missing saved ID can return silently after both edges
                // look stable. Wait in place before reporting it missing.
                if(endReads>=3 && !repeat && (next.Count==expected.Count || ++extraReads>3))
                {
                    if(next.Count==expected.Count)
                    {
                        if(olderProbes==0 && !recheckExtras.IsSubsetOf(keys)) return Stop(ReviewStop.Disappeared);
                        var result=Confirm(olderProbes>0);
                        if(result==null && probeOlder && !f.Top && olderProbes<8)
                        {
                            olderProbes++;
                            endReads=0;
                            lastEnd=null;
                            CommitEdges();
                            await history.Move(source,saved.Thread,"careful",ct);
                            await control.Wait(control.Interval,ct);
                            continue;
                        }
                        if(result==null) return null;
                        // A pause or cancellation inside the guard must not
                        // waive an extra whose two endpoints were seen apart.
                        if(!durable.IsSupersetOf(required))
                        {
                            durable.UnionWith(required);
                            report(next.Count,expected.Count,durable.ToArray());
                        }
                        if(await history.Guard(source,saved.Thread,ct))
                        {
                            var remaining=Outstanding?.Where(g=>!VerifyInRange(g) && !AfterRange(g)).ToArray();
                            Outstanding=remaining is {Length:>0} ? remaining : null;
                            return result;
                        }
                        // The page changed or a pause intervened. Keep the
                        // obligations durable and verify the edge again in place.
                        if(olderProbes==0) recheckExtras.UnionWith(keys.Where(k=>!expected.ContainsKey(k)));
                        ResetCurrentEdges(clearLaterCommitted:high>=0,clearEarlierCommitted:low>=0);
                        endReads=0;
                        lastEnd=null;
                        continue;
                    }
                    if(high>=0 || checkedJump)
                    {
                        if(history.Expired) return Confirm(olderProbes>0);
                        await history.Wait(HistoryBlock.Loading,ct);
                        continue;
                    }
                    // The viewport may have jumped over a missing section.
                    // Allow one bounded return, then require fresh edge reads.
                    checkedJump=true;
                    endReads=extraReads=0;
                    CommitEdges();
                    await history.Move(source,saved.Thread,"backtrack",ct);
                    await control.Wait(control.Interval,ct);
                    continue;
                }
            }
            else endReads=0;
            // Only charge the navigation limit for actual navigation reads.
            // Waiting for a delayed endpoint uses the elapsed retry budget.
            if(next.Count==previous && ++idle>100) return repeat ? Stop(ReviewStop.Unconfirmed) : null;
            retries=0;
            bool hold=low>=0 || repeat || previous==0;
            if(!hold)
            {
                CommitEdges();
                await history.Move(source,saved.Thread,backtracks>0 ? "careful" : "older",ct);
            }
            control.ObserveClean(!history.Careful && !hold && backtracks==0 && keys.Length>=3);
            if(!hold && control.Settle!=null) await control.Settle(control.Interval,ct);
            else await control.Wait(control.Interval,ct);
        }
    }
}
