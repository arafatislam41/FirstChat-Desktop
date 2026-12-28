namespace FirstChat;

// Before the first batch there is no database order yet. Keep the precedence
// constraints of partial reads. A shorter view may commit only a proven suffix.
internal static class StartupOrder
{
    public static Checkpoint Observe(Checkpoint cp,string[] keys,out bool suffix,out bool conflict)
    {
        suffix=false;
        conflict=false;
        var first=cp.StartupPrefix ?? keys;
        var windows=cp.StartupWindows ?? [];
        if(windows.Length==0 && cp.StartupExtra==null && keys.SequenceEqual(first))
        {
            suffix=true;
            if(cp.StartupPrefix!=null && cp.StartupMissing==0 && !cp.StartupConflict) return cp;
            return cp with { StartupPrefix=first,StartupMissing=0,StartupConflict=false };
        }
        var all=first.Concat(cp.StartupExtra ?? []).Concat(keys).ToHashSet();
        if(all.Count>50000) throw new CoverageException("Startup history too large");
        var edges=new Dictionary<string,HashSet<string>>();
        var degree=all.ToDictionary(key=>key,_=>0);
        bool Link(string[] sequence)
        {
            bool changed=false;
            for(int i=1;i<sequence.Length;i++)
            {
                string left=sequence[i-1], right=sequence[i];
                if(!edges.TryGetValue(left,out var list)) edges[left]=list=[];
                if(list.Add(right)) { degree[right]++; changed=true; }
            }
            return changed;
        }
        Link(first);
        foreach(var window in windows) Link(window);
        bool added=Link(keys);
        var ready=new Queue<string>(degree.Where(pair=>pair.Value==0).Select(pair=>pair.Key));
        bool unique=true;
        var order=new List<string>(all.Count);
        while(ready.Count>0)
        {
            if(ready.Count>1) unique=false;
            var left=ready.Dequeue();
            order.Add(left);
            if(!edges.TryGetValue(left,out var following)) continue;
            foreach(string right in following)
                if(--degree[right]==0) ready.Enqueue(right);
        }
        int missing=all.Count-keys.Length;
        conflict=order.Count!=all.Count;
        // Discard the entire contradictory read. Never import an ID whose
        // ordering constraints were rejected along with the cycle.
        if(conflict) return cp with {StartupConflict=true};
        if(unique)
        {
            suffix=order.Skip(missing).SequenceEqual(keys);
            if(!cp.StartupConflict && missing==cp.StartupMissing && windows.Length==0 &&
                cp.StartupExtra==null && first.SequenceEqual(order)) return cp;
            return cp with {StartupPrefix=order.ToArray(),StartupExtra=null,StartupWindows=null,
                StartupMissing=missing,StartupConflict=false};
        }
        // Never overwrite good constraints with a contradictory read. If two
        // orderings are possible, persist both partial windows for the next read.
        if(added)
        {
            if(windows.Length>=64 || windows.Sum(w=>w.Length)+keys.Length>100000)
                throw new CoverageException("Too many partial startup windows");
            windows=[..windows,keys];
        }
        else if(!cp.StartupConflict && cp.StartupMissing==missing) return cp;
        return cp with {StartupPrefix=first,StartupWindows=windows,StartupExtra=all.Except(first).ToArray(),
            StartupMissing=missing,StartupConflict=false};
    }
}
