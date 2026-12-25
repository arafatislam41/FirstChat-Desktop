namespace FirstChat;

// Recheck the exact closed interval [oldest saved ID, original cutoff].
// This adapter never writes to the source session. Its temporary counter has
// a different session and cannot certify the beginning of the actual chat.
internal sealed class SavedRange(IConversationAdapter source, Store original, Checkpoint saved, ScanControl control)
    : IConversationAdapter, IPositionHint
{
    internal sealed record Result(Item[] Additions, string[] Edge, string[] Tip);
    readonly Dictionary<string,(int Role,string Who,bool Event)> expected = original.SavedIdentities(saved.Id);
    readonly HashSet<string> required = new(saved.Review ?? []);
    sealed record Claim(string Right, Item[] Items, string Signature, int Reads);
    readonly Dictionary<string,Claim> claims = new();
    readonly HashSet<string> visited = new();
    readonly Dictionary<string, List<(int Window,int Offset)>> order = BuildOrder(saved);
    bool started, reached, positioned, reordered;
    static Dictionary<string, List<(int Window,int Offset)>> BuildOrder(Checkpoint cp)
    {
        var map = new Dictionary<string, List<(int,int)>>();
        string[][] windows = [cp.Previous, cp.Latest, ..cp.Anchors ?? []];
        for (int i=0;i<windows.Length;i++)
        for (int j=0;j<windows[i].Length;j++)
        {
            string key = windows[i][j];
            if (!map.TryGetValue(key,out var positions)) map[key]=positions=[];
            positions.Add((i,j));
        }
        return map;
    }
    int attempts;
    public string Failure { get; private set; } = "Saved history differs. Retry this scan or run a separate recount.";
    Result? Stop(string reason)
    {
        Failure=reason;
        return null;
    }
    Action<int,int,string[]>? progress;

    public async Task<Result?> Verify(CancellationToken ct, Action<int,int,string[]> report)
    {
        if (expected.Count==0 || !expected.ContainsKey(saved.Latest[^1]) || !expected.ContainsKey(saved.Previous[0]))
            return null;
        progress = report;
        using var temp = new Store(":memory:");
        var seed = Checkpoint.New(saved.Thread) with { ParticipantScope=saved.ParticipantScope ?? saved.Id };
        var interval = await new Counter(this,temp,control,p=>{
            if (p.Session.State=="STALLED") Detail = p.Detail;
        }).Run(seed,false,ct);
        ct.ThrowIfCancellationRequested();
        if (reordered) return Stop("Saved message order changed. Keep this result and recount separately.");
        if (!reached || interval.State!="COMPLETED" || !temp.MatchesTotals(interval))
            return Stop("Could not validate the saved range. Retry in the original chat.");
        var observed = temp.SavedIdentities(interval.Id);
        if (expected.Keys.Any(key=>!observed.ContainsKey(key)))
            return Stop("Some saved messages are unavailable. The original total was preserved.");
        if (expected.Any(pair => observed[pair.Key]!=pair.Value))
            return Stop("Sender or event changed. Keep this result and recount separately.");
        var additions = new Dictionary<string,Item>();
        foreach (var claim in claims.Values)
        {
            foreach (var row in claim.Items)
                if (claim.Reads<2 || row.Role==0 || !additions.TryAdd(row.Key,row))
                    return Stop("Extra message needs more evidence. Recheck this scan.");
        }
        if (!required.SetEquals(additions.Keys))
            return Stop("An unexpected ID disappeared. Verify again before continuing.");
        // Keep insertions in the stored boundary itself. Only a witnessed
        // chain between two consecutive saved IDs may extend that boundary.
        string[]? Extend(string[] window)
        {
            var result = new List<string>();
            for (int i=0;i<window.Length;i++)
            {
                var key=window[i];
                result.Add(key);
                if (i==window.Length-1) continue;
                if (!claims.TryGetValue(key,out var claim)) continue;
                if (claim.Right!=window[i+1]) return null;
                result.AddRange(claim.Items.Select(x=>x.Key));
            }
            return result.ToArray();
        }
        var edge = Extend(saved.Previous);
        var tip = Extend(saved.Latest);
        return edge==null || tip==null ? null : new(additions.Values.ToArray(),edge,tip);
    }

    internal string Detail { get; private set; } = "";
    public async Task<Frame> ObserveAsync(string route,CancellationToken ct)
    {
        Frame f;
        while (true)
        {
            f=await source.ObserveAsync(route,ct);
            if (f.Route!=saved.Thread || f.Lost || f.CallActive || f.Busy || f.Gaps is {Length:>0}) return f;
            if (started || f.Rows.Any(x=>x.Key==saved.Latest[^1])) break;
            if (++attempts>250 || positioned && f.Top) throw new CoverageException("Missing original cutoff");
            await source.MoveAsync(route, !positioned && !f.Bottom ? "latest" : "older",ct);
            positioned=true;
            await control.Wait(control.Interval,ct);
        }
        int high = Array.FindLastIndex(f.Rows,x=>x.Key==saved.Latest[^1]);
        int low = Array.FindIndex(f.Rows,x=>x.Key==saved.Previous[0]);
        if (high>=0) started=true;
        if (low>=0) reached=true;
        int end = high>=0 ? high+1 : f.Rows.Length;
        if (low>=end) throw new CoverageException("Saved boundary reversed");
        var rows=f.Rows[Math.Max(low,0)..end];
        var items=rows.Where(x=>x.Stable).GroupBy(x=>x.Key).Select(MessageIdentityEngine.Merge).ToArray();
        var keys=items.Select(x=>x.Key).ToArray();
        var positions = new Dictionary<int,int>();
        foreach (var key in keys.Where(expected.ContainsKey))
        {
            visited.Add(key);
            if (!order.TryGetValue(key,out var anchors)) continue;
            foreach (var entry in anchors)
            {
                if (positions.TryGetValue(entry.Window,out var last) && entry.Offset <= last)
                    reordered = true;
                positions[entry.Window]=entry.Offset;
            }
        }
        // Compare the saved IDs separately from possible insertions. A virtual
        // list can reveal the middle of a batch while dropping its outer rows.
        // Only a complete run between two saved IDs can establish a claim.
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
            if (left>=0)
            {
                var from=keys[left];
                if (left+1==i) claims.Remove(from);
                else
                {
                    var batch=items[(left+1)..i];
                    string signature=Token.Hash(string.Join('|',batch.Select(row=>
                        row.Key+Token.Hash(row.Sender??"")+row.Role+row.Kind+row.PhotoCount)));
                    int reads=claims.TryGetValue(from,out var old) && old.Right==key && old.Signature==signature
                        ? old.Reads+1 : 1;
                    claims[from]=new(key,batch,signature,reads);
                }
            }
            left=i;
        }
        progress?.Invoke(visited.Count,expected.Count,required.ToArray());
        var prior=rows.Where(row=>!row.Stable || expected.ContainsKey(row.Key)).ToArray();
        return f with { Rows=prior, Bottom=high>=0, Top=low>=0, Evidence=low>=0 };
    }

    public Task MoveAsync(string route,string action,CancellationToken ct)
    {
        if(action=="latest") { started=false; positioned=true; }
        return source.MoveAsync(route,action,ct);
    }

    public Task<bool> Restore(string route,double position,double height,CancellationToken ct) =>
        source is IPositionHint hint ? hint.Restore(route,position,height,ct) : Task.FromResult(false);
}
