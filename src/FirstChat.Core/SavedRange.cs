namespace FirstChat;

// Compare the closed interval [oldest saved ID, original cutoff]. Never use
// scroll coordinates, elapsed time or a second running count as evidence.
internal sealed class SavedRange(IConversationAdapter source, Store original, Checkpoint saved, ScanControl control)
{
    internal sealed record Result(Item[] Additions, string[] Edge, string[] Tip);
    sealed record Claim(string Right, Item[] Items, string Signature, int Reads);
    readonly Dictionary<string,(int Role,string Who,bool Event)> expected = original.SavedIdentities(saved.Id);
    readonly HashSet<string> required = new(saved.Review ?? []);
    readonly Dictionary<string,Claim> claims = new();
    readonly Dictionary<string,HashSet<string>> next = new();
    readonly string oldest = saved.Previous[0], newest = saved.Latest[^1];
    public string Failure { get; private set; } = "Saved history differs. Retry this scan or run a separate recount.";
    Result? Stop(string reason)
    {
        Failure=reason;
        return null;
    }
    bool Matches(Item row)
    {
        if (!expected.TryGetValue(row.Key,out var prior)) return true;
        string who = row.Role switch { 0 => "unknown", 1 => "self", _ => row.Sender! };
        return prior == (row.Role, Token.Hash((saved.ParticipantScope ?? saved.Id)+":"+who), row.Event);
    }

    // Virtualized windows sometimes lose the first row but still share a
    // stretch of the same timeline. Retain every observed precedence. A
    // missing link, a cycle or multiple valid orders cannot certify the range.
    Dictionary<string,int>? UniqueOrder()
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

    Result? Confirm()
    {
        if(next.Count!=expected.Count)
            return Stop("Some saved messages are unavailable. The original total was preserved.");
        var rank=UniqueOrder();
        if(rank==null)
            return Stop("Saved message order changed. Keep this result and recount separately.");
        var additions=new Dictionary<string,Item>();
        foreach(var (left,claim) in claims)
        {
            if(claim.Reads<2 || rank[claim.Right]!=rank[left]+1)
                return Stop("Extra message needs more evidence. Recheck this scan.");
            foreach(var row in claim.Items)
                if(row.Role==0 || !additions.TryAdd(row.Key,row))
                    return Stop("Extra message needs more evidence. Recheck this scan.");
        }
        if(!required.SetEquals(additions.Keys))
            return Stop("An unexpected ID disappeared. Verify again before continuing.");

        string[]? Extend(string[] window)
        {
            var result=new List<string>();
            for(int i=0;i<window.Length;i++)
            {
                string key=window[i];
                result.Add(key);
                if(i==window.Length-1) break;
                if(rank[window[i+1]]!=rank[key]+1) return null;
                if(claims.TryGetValue(key,out var claim))
                    result.AddRange(claim.Items.Select(x=>x.Key));
            }
            return result.ToArray();
        }
        var edge=Extend(saved.Previous);
        var tip=Extend(saved.Latest);
        return edge==null || tip==null ? null : new(additions.Values.ToArray(),edge,tip);
    }

    bool Observe(Item[] rows, string[] keys)
    {
        bool repeat=false;
        int left=-1;
        for(int i=0;i<keys.Length;i++)
        {
            string key=keys[i];
            if(!expected.ContainsKey(key))
            {
                required.Add(key);
                if(required.Count>2048) throw new CoverageException("Too many unverified IDs");
                continue;
            }
            if(!next.ContainsKey(key)) next[key]=[];
            if(left>=0)
            {
                var from=keys[left];
                next[from].Add(key);
                // An insertion is evidence only between two remembered IDs.
                // A later empty view revokes the proof but keeps the obligation.
                if(left+1==i) claims.Remove(from);
                else
                {
                    var batch=rows[(left+1)..i];
                    string signature=Token.Hash(string.Join('|',batch.Select(row=>
                        row.Key+Token.Hash(row.Sender??"")+row.Role+row.Kind+row.PhotoCount)));
                    int reads=claims.TryGetValue(from,out var old) && old.Right==key && old.Signature==signature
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
        bool positioned=false;
        int attempts=0, retries=0, idle=0, backtracks=0, endReads=0;
        var gaps=new HashSet<RenderGap>();
        string? lastEnd=null;
        async Task<bool> Retry()
        {
            if(++retries>20) return false;
            await control.Wait(Math.Min(1200,150*retries),ct);
            return true;
        }
        while(true)
        {
            await control.Wait(0,ct);
            Frame f;
            try { f=await source.ObserveAsync(saved.Thread,ct); }
            catch(Exception e) when(e is CoverageException or TimeoutException or System.Runtime.InteropServices.COMException)
            {
                if(!await Retry()) return null;
                continue;
            }
            if(f.Route!=saved.Thread || f.Lost) return null;
            if(f.CallActive || control.Paused)
            {
                await control.Wait(1500,ct);
                continue;
            }
            foreach(var gap in f.Gaps ?? []) gaps.Add(gap.AsKeys());
            if(f.Busy || f.Gaps is {Length:>0} || f.Rows.Length==0 || f.Rows.Any(x=>!x.Event && !x.Stable))
            {
                if(!await Retry()) return Stop("Message still loading. Resume this scan.");
                continue;
            }
            var rows=f.Rows.Where(x=>x.Stable).GroupBy(x=>x.Key).Select(MessageIdentityEngine.Merge).ToArray();
            var keys=rows.Select(x=>x.Key).ToArray();
            foreach(var trio in f.Transient ?? [])
            {
                if(trio.Length!=3 || trio.Any(string.IsNullOrEmpty)) return null;
                var gap=new RenderGap(trio[0],trio[1],trio[2]).AsKeys();
                if(keys.Contains(gap.Left) && keys.Contains(gap.Right) && !next.ContainsKey(gap.Id!))
                    gaps.Add(gap);
            }
            if(gaps.Any(g=>g.Locate(keys)<0))
            {
                if(!await Retry()) return Stop("Message still loading. Resume this scan.");
                continue;
            }
            gaps.Clear();
            int high=Array.IndexOf(keys,newest), low=Array.IndexOf(keys,oldest);
            if(next.Count==0 && high<0)
            {
                if(++attempts>250 || positioned && f.Top) return null;
                await source.MoveAsync(saved.Thread,!positioned && !f.Bottom ? "latest" : "older",ct);
                positioned=true;
                await control.Wait(control.Interval,ct);
                continue;
            }
            int end=high<0 ? keys.Length : high+1;
            if(low>=end) return null;
            rows=rows[Math.Max(0,low)..end];
            keys=keys[Math.Max(0,low)..end];
            if(next.Count>0 && !keys.Any(next.ContainsKey))
            {
                if(++backtracks>12) return Stop("Could not validate the saved range. Retry in the original chat.");
                await source.MoveAsync(saved.Thread,"backtrack",ct);
                await control.Wait(control.Interval,ct);
                continue;
            }
            if(!rows.All(Matches))
            {
                if(!await Retry()) return Stop("Sender or event changed. Keep this result and recount separately.");
                continue;
            }
            foreach(var item in rows) item.Validate();
            int previous=next.Count;
            bool repeat=Observe(rows,keys);
            report(next.Count,expected.Count,required.ToArray());
            ct.ThrowIfCancellationRequested();
            if(next.Count>previous) idle=backtracks=0;
            else if(++idle>80) return null;
            if(low>=0)
            {
                var signature=Token.Hash(string.Join('|',keys));
                endReads=signature==lastEnd ? endReads+1 : 1;
                lastEnd=signature;
                if(endReads>=3 && !repeat) return Confirm();
            }
            else endReads=0;
            retries=0;
            bool hold=low>=0 || repeat || previous==0;
            if(!hold) await source.MoveAsync(saved.Thread,backtracks>0 ? "careful" : "older",ct);
            control.ObserveClean(!hold && backtracks==0 && keys.Length>=3);
            if(!hold && control.Settle!=null) await control.Settle(control.Interval,ct);
            else await control.Wait(control.Interval,ct);
        }
    }
}
