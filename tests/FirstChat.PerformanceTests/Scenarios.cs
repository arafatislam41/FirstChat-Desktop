using FirstChat;

static class Scenarios
{
    const string Thread = "https://fixture.invalid/t/test";
    sealed class Feed(Frame[] steps) : IConversationAdapter
    {
        int read;
        public Task<Frame> ObserveAsync(string route, CancellationToken token) =>
            Task.FromResult(read < 128 ? steps[Math.Min(read++,steps.Length-1)] : throw new Exception("No convergence"));
        public Task MoveAsync(string route, string action, CancellationToken token) => Task.CompletedTask;
    }

    public static async Task CrashProbe(string file, bool child)
    {
        if(child && File.Exists(file)) throw new IOException("Expected a fresh fixture.");
        using var db=new Store(file);
        var full=new Frame(Thread, Enumerable.Range(0,10).Select(i=>new Item($"m{i}","You",true,null,"text")).ToArray(),
            true,true,true,false,false);
        var early=full with {Rows=full.Rows.Where((_,i)=>i!=3).ToArray()};
        bool slot=Path.GetFileName(file)=="unrendered.db";
        if(slot)early=early with {Busy=true,Gaps=[new("m2","m3","m4")]};
        var state=child?Checkpoint.New(Thread):db.Recent().Single();
        if (!child && (state.Total!=(slot?0:9) || state.Awaiting!=1)) throw new InvalidDataException("Lost checkpoint");
        var cp=await new Counter(new Feed(child?[early,early,early,full]:[full]),db,
            new ScanControl{Delay=(_,_)=>Task.CompletedTask}, p=>{
                if (child && p.Session.Awaiting==1) Environment.Exit(75);
            }).Run(state,false,default);
        if(cp.Total!=10 || cp.State!="COMPLETED" || !db.MatchesTotals(cp)) throw new InvalidDataException("Recovery failed");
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
