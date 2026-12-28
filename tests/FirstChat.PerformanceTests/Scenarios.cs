using FirstChat;

static class Scenarios
{
    const string Thread = "https://fixture.invalid/t/test";
    sealed class Feed(Frame[] steps,int maxReads=128) : IConversationAdapter
    {
        int read;
        public Task<Frame> ObserveAsync(string route, CancellationToken token) =>
            Task.FromResult(read < maxReads ? steps[Math.Min(read++,steps.Length-1)] : throw new Exception("No convergence"));
        public Task MoveAsync(string route, string action, CancellationToken token) => Task.CompletedTask;
    }

    sealed class TwoWindows(Frame bottom,Frame top) : IConversationAdapter
    {
        public int Moves;
        int reads;
        public Task<Frame> ObserveAsync(string route,CancellationToken token) =>
            Task.FromResult(++reads>100 ? throw new InvalidDataException("Failed to locate displaced prefix") :
                Moves==0 ? bottom : top);
        public Task MoveAsync(string route,string action,CancellationToken token)
        {
            if(action is not ("older" or "careful") || ++Moves!=1) throw new InvalidDataException("Unexpected movement");
            return Task.CompletedTask;
        }
    }

    static async Task ClippedStartup(Store db,Frame full,bool child)
    {
        var extra=new Item("extra","You",true,null,"voice");
        var rows=full.Rows;
        var partial=full with {Rows=[..rows[..3],extra,..rows[4..]]};
        var control=new ScanControl {Delay=(_,_)=>Task.CompletedTask};
        if(child)
        {
            await new Counter(new Feed([full,partial]),db,control,p=>{
                if(p.Session.StartupWindows is {Length:>0}) Environment.Exit(75);
            }).Run(Checkpoint.New(Thread),false,default);
            throw new InvalidDataException("Did not persist both startup views");
        }
        var saved=db.Recent().Single();
        if(saved.Total!=0 || saved.Awaiting!=1 || saved.StartupWindows is not {Length:>0})
            throw new InvalidDataException("Lost startup order");
        Item[] expected=[..rows[..4],extra,..rows[4..]];
        var newer=new Item("new","You",true,null,"text");
        var bottom=full with {Rows=[..expected[2..],newer],Top=false,Evidence=false};
        var top=full with {Rows=expected[..7],Bottom=false};
        var windows=new TwoWindows(bottom,top);
        var cp=await new Counter(windows,db,control,_=>{}).Run(saved,false,default);
        if(cp.State!="COMPLETED" || cp.Total!=11 || cp.Voices!=1 || cp.Duplicates!=0 || cp.Awaiting!=0 ||
            windows.Moves!=1 || !db.MatchesTotals(cp) || db.Has(cp.Id,newer.Key) ||
            !db.AllKnown(cp.Id,expected.Select(x=>x.Key).ToArray()))
            throw new InvalidDataException("Clipped startup recovery failed");
    }

    static async Task InterruptedReview(Store db,Frame full,bool child,string file,bool startup)
    {
        var control=new ScanControl {Delay=(_,_)=>Task.CompletedTask};
        var rows=full.Rows;
        var extra=new Item("late","You",true,null,"voice");
        var original=full with {Rows=rows[..5]};
        var altered=original with {Rows=[rows[0],rows[1],extra,rows[3],rows[4]]};
        var correct=original with {Rows=[..rows[..3],extra,rows[3],rows[4]]};
        if(child)
        {
            if(startup)
            {
                var wrong=original with {Rows=[rows[0],rows[9],rows[1],rows[3],rows[2],rows[4]]};
                var held=await new Counter(new Feed([original,altered,wrong]),db,control,_=>{})
                    .Run(Checkpoint.New(Thread),false,default);
                if(held.StartupConflict && held.State=="STALLED") Environment.Exit(75);
                throw new InvalidDataException("Expected startup conflict");
            }
            var saved=original with {Rows=[rows[0],rows[1],rows[3],rows[4]]};
            var gap=original with {Busy=true,Gaps=[new("m2","late","m3")]};
            using var cancel=new CancellationTokenSource();
            var pending=await new Counter(new Feed([saved,saved,saved,original,gap]),db,control,p=>{
                if(p.Session.Rendering!=null) cancel.Cancel();
            }).Run(Checkpoint.New(Thread),false,cancel.Token);
            await new Counter(new Feed([correct]),db,control,p=>{
                if(p.Session.Review is {Length:>0} && p.Session.Pending!=null &&
                    p.Session.Rendering!=null && p.Session.Total==4) Environment.Exit(75);
            }).Run(pending,false,default);
            throw new InvalidDataException("Expected interrupted review");
        }
        var cp=db.Recent().Single();
        if(startup ? !cp.StartupConflict || cp.StartupExtra?.Length!=1 || cp.StartupExtra[0]!=extra.Key :
            cp.Pending==null || cp.Rendering==null || cp.Review is not {Length:>0} || cp.Total!=4)
            throw new InvalidDataException("Lost restart evidence");
        var report=Analytics.Compute(db,cp,false).Summary;
        if(report.Review!=null || report.Pending!=null || report.Rendering!=null || report.StartupPrefix!=null ||
            report.StartupExtra!=null || report.StartupWindows!=null || report.StartTip!=null || report.Awaiting!=cp.Awaiting)
            throw new InvalidDataException("Unredacted evidence");
        string backup=file+".fchistory";
        if(db.BackupHistory(backup)!=1) throw new InvalidDataException("Backup failed");
        using var restored=new Store(file+".restored");
        if(restored.RestoreHistory(backup)!=1) throw new InvalidDataException("Restore failed");
        var reopened=restored.Read(cp.Id)!;
        if(reopened.OrderWindows!=cp.OrderWindows || reopened.Awaiting!=cp.Awaiting)
            throw new InvalidDataException("Backup changed evidence");
        var done=await new Counter(new Feed([correct]),restored,control,_=>{}).Run(reopened,false,default);
        if(done.State!="COMPLETED" || done.Total!=6 || done.Awaiting!=0 || done.Voices!=1 ||
            done.Duplicates!=0 || done.OrderWindows<=cp.OrderWindows || !restored.MatchesTotals(done) ||
            !restored.AllKnown(done.Id,correct.Rows.Select(x=>x.Key).ToArray()))
            throw new InvalidDataException("Recovery from interrupted backup failed");
    }

    static async Task InterruptedEdge(Store db,Frame full,bool child)
    {
        var rows=full.Rows;
        var original=full with {Rows=[rows[0],rows[1],rows[4],rows[5]]};
        var control=new ScanControl {Delay=(_,_)=>Task.CompletedTask};
        if(child)
        {
            var saved=db.Commit(Checkpoint.New(Thread) with {State="STALLED"},original.Rows,
                [rows[0].Key,rows[1].Key],latest:[rows[4].Key,rows[5].Key]);
            var bottom=full with {Rows=rows[4..6],Top=false,Evidence=false};
            var edge=full with {Rows=rows[..2],Bottom=false,Busy=true,
                Gaps=[new("m2","m3",null),new("m1","m2","m3")]};
            await new Counter(new Feed([bottom,bottom,edge]),db,control,p=>{
                if(p.Session.Rendering?.Length==2 && p.Session.Total==4) Environment.Exit(75);
            }).Run(saved,false,default);
            throw new InvalidDataException("Expected interrupted edge");
        }
        var held=db.Recent().Single();
        if(held.Rendering?.Length!=2 || held.Total!=4 || held.Review==null)
            throw new InvalidDataException("Lost adjacent gaps after interruption");
        var missing=await new Counter(new Feed([original]),db,control,_=>{}).Run(held,false,default);
        if(missing.State!="STALLED" || missing.Total!=4 || missing.Rendering?.Length!=2)
            throw new InvalidDataException("Missing edge was treated as complete");
        var done=await new Counter(new Feed([full]),db,control,_=>{}).Run(db.Read(held.Id)!,false,default);
        if(done.State!="COMPLETED" || done.Total!=6 || done.Awaiting!=0 || done.Duplicates!=0 ||
            !db.MatchesTotals(done) || !db.AllKnown(done.Id,rows[..6].Select(r=>r.Key).ToArray()) ||
            db.AnyKnown(done.Id,rows[6..].Select(r=>r.Key).ToArray()))
            throw new InvalidDataException("Wrong IDs on edge recovery");
    }

    public static async Task CrashProbe(string file, bool child)
    {
        if(child && File.Exists(file)) throw new IOException("Expected a fresh fixture.");
        using var db=new Store(file);
        var full=new Frame(Thread, Enumerable.Range(0,10).Select(i=>new Item($"m{i}","You",true,null,"text")).ToArray(),
            true,true,true,false,false);
        if(Path.GetFileName(file)=="adjacent-edge.db")
        {
            await InterruptedEdge(db,full,child);
            return;
        }
        if(Path.GetFileName(file) is "range.db" or "conflict.db")
        {
            await InterruptedReview(db,full,child,file,Path.GetFileName(file)=="conflict.db");
            return;
        }
        if(Path.GetFileName(file)=="clipped-startup.db")
        {
            await ClippedStartup(db,full,child);
            return;
        }
        var early=full with {Rows=full.Rows.Where((_,i)=>i!=3).ToArray()};
        bool slot=Path.GetFileName(file)=="unrendered.db";
        bool startup=Path.GetFileName(file)=="startup.db";
        if(slot)early=early with {Busy=true,Gaps=[new("m2","m3","m4")]};
        var state=child?Checkpoint.New(Thread):db.Recent().Single();
        if (!child && (state.Total!=(slot||startup?0:9) || state.Awaiting!=1)) throw new InvalidDataException("Lost checkpoint");
        Frame[] sequence=child ? startup ? [full,early] : [early,early,early,full] : [full];
        if(startup && !child)
        {
            // Three startup observations per retry, bounded even if the key never returns.
            var held=await new Counter(new Feed([early],180),db,new ScanControl{Delay=(_,_)=>Task.CompletedTask},_=>{})
                .Run(state,false,default);
            if(held.Total!=0 || held.State!="STALLED" || held.Awaiting!=1) throw new InvalidDataException("Skipped missing startup row");
            state=db.Read(held.Id)!;
            sequence=[full with {Rows=[..full.Rows,new Item("new","You",true,null,"text")]}];
        }
        var cp=await new Counter(new Feed(sequence),db,
            new ScanControl{Delay=(_,_)=>Task.CompletedTask}, p=>{
                if (child && p.Session.Awaiting==1) Environment.Exit(75);
            }).Run(state,false,default);
        if(cp.Total!=10 || cp.State!="COMPLETED" || !db.MatchesTotals(cp) || cp.Duplicates!=0 ||
            !db.AllKnown(cp.Id,full.Rows.Select(x=>x.Key).ToArray())) throw new InvalidDataException("Recovery failed");
    }

    public static async Task Run(int count, string file)
    {
        using var s = new Store(file);
        int completed = 0, stopped = 0, retried = 0;
        string[] kinds = ["photo","voice","text","link","reel","voice","video-call","missed-call","text"];
        var fast = new ScanControl { Delay = (_,_) => Task.CompletedTask };
        for (int seed = 0; seed < count; seed++)
        {
            var random = new Random(seed);
            int n = random.Next(6,36), missing = random.Next(1,n-1);
            var rows = Enumerable.Range(0,n).Select(i => new Item("m"+i, i%2==0?"You":"Other",i%2==0,1700000000000+i,
                i==0 || i==n-1 ? "text" : kinds[random.Next(kinds.Length)],"sample")).ToArray();
            var truth = rows.Where(x=>!x.Event).ToArray();
            var whole = new Frame(Thread,rows,true,true,true,false,false);
            var early = whole with { Rows=rows.Where((_,i)=>i!=missing).ToArray() };
            var busy = whole with { Busy=true, CallActive=true };
            var duplicate = whole with { Rows=rows.SelectMany(x=>random.Next(2)==0?new[]{x,x}:new[]{x}).ToArray() };
            var arrival = whole with { Rows=[..rows, new Item("new","Other",false,null,"text")] };
            var delayed = whole with { Rows=rows.Select(x=>x.Kind is "voice" or "photo" or "reel" or "link" ? x with { Kind="text" } : x).ToArray() };
            Frame[] frames = (seed%15) switch
            {
                0 => [whole],
                1 => [early,early,early,whole,early],
                2 => [early,early,early,whole,busy,early],
                3 => [early,early,early,whole,busy,whole],
                4 => [whole,arrival,arrival,busy,arrival],
                5 => [duplicate,duplicate,duplicate,whole],
                6 => [delayed,delayed,delayed,whole],
                7 => [whole,whole,whole,whole with { Route="another" }],
                8 => [whole,whole,whole,whole with { Rows=[..rows,rows[0] with { Mine=false, Sender="Other" }] }],
                9 => [early,early,early,whole,early,whole],
                10 => [early with {Gaps=[new(rows[missing-1].Id,rows[missing].Id,rows[missing+1].Id)]},busy,whole],
                11 => [early with {Gaps=[new(rows[missing-1].Id,null,rows[missing+1].Id)]},arrival],
                12 => [early with {Gaps=[new(rows[missing-1].Id,rows[missing].Id,rows[missing+1].Id)]},early],
                13 => [early with {Gaps=[new(rows[missing-1].Id,rows[missing].Id,rows[missing+1].Id)]},
                    whole with {Rows=rows.Select((r,i)=>i==missing?r with{Id="replacement"}:r).ToArray()}],
                _ => [early with { Gaps=[new(rows[missing-1].Id,rows[missing].Id,rows[missing+1].Id)] },whole,duplicate]
            };
            var cp=await new Counter(new Feed(frames),s,fast,_=>{}).Run(Checkpoint.New(Thread),false,default);
            bool stop = seed%15 is 1 or 2 or 7 or 8 or 12 or 13;
            void Require(bool valid) { if(!valid) throw new InvalidDataException($"Seed {seed} {cp.State} total {cp.Total}"); }
            Require(cp.Balanced && s.MatchesTotals(cp) && s.Messages(cp.Id).Length==0 && cp.Total<=truth.Length);
            if (stop)
            {
                Require(cp.State is "STALLED" or "WAITING_FOR_CONVERSATION");
                stopped++;
                if(seed%15 is 1 or 2 or 12 or 13)
                {
                    Require(cp.Awaiting==1);
                    cp=await new Counter(new Feed([whole]),s,fast,_=>{}).Run(s.Read(cp.Id)!,false,default);
                    retried++;
                }
                else continue;
            }
            Require(cp.State=="COMPLETED" && cp.Awaiting==0 && cp.Total==truth.Length &&
                cp.Mine==truth.Count(x=>x.Mine) && cp.Other==truth.Count(x=>!x.Mine) &&
                cp.Voices==truth.Count(x=>x.Kind=="voice") && cp.Calls==n-truth.Length &&
                cp.Shares==truth.Count(x=>x.Kind is "reel" or "photo" or "link") &&
                rows.All(x=>s.Disagreement(cp.Id,x,false)==null) &&
                s.AllKnown(cp.Id,rows.Select(x=>x.Key).ToArray()) && !s.Has(cp.Id,arrival.Rows[^1].Key) && s.Messages(cp.Id).Length==0);
            completed++;
            if((seed+1)%500==0)Console.WriteLine($"checked={seed+1} completed={completed} safeStops={stopped} resumed={retried}");
        }
        Console.WriteLine($"PASS seeds=0..{count-1} completed={completed} safeStops={stopped} resumed={retried}");
    }
}
