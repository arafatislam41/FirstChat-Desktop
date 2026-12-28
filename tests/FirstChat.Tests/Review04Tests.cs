using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    // Change the size of each virtualized window only after movement. The
    // oldest and newest IDs are initially silent, with no spinner or gap.
    sealed class RangeReplay(Item[] truth,int seed) : IConversationAdapter,IHistoryGuard
    {
        readonly Random random=new(seed);
        int end=truth.Length, width=10, reads, sinceMove;
        bool blocked;
        public int Moves,Checks;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)
        {
            if(++reads>300) throw new InvalidOperationException("Replay did not converge");
            int start=Math.Max(0,end-width);
            bool bottom=end==truth.Length,top=start==0;
            var rows=truth[start..end];
            sinceMove++;
            bool delayed=(bottom || top) && sinceMove<=3;
            if(delayed) rows=bottom?rows[..^1]:rows[1..];
            var block=sinceMove!=1 || top || bottom ? HistoryBlock.None :
                ((seed+Moves)%3) switch {0=>HistoryBlock.Syncing,1=>HistoryBlock.Call,_=>HistoryBlock.Offline};
            blocked=delayed || block!=HistoryBlock.None;
            if(bottom && !delayed) rows=[..rows,M(10000)];
            return Task.FromResult(new Frame(T,rows,bottom,top,top,false,false,Position:start,Height:truth.Length)
                {Block=block});
        }
        public Task MoveAsync(string thread,string action,CancellationToken ct)
        {
            if(blocked || action is not ("older" or "careful") || end<=width)
                throw new InvalidOperationException("Moved away from unresolved evidence");
            end=end-width+5;
            width=random.Next(9,16);
            sinceMove=0;
            Moves++;
            return Task.CompletedTask;
        }
        public Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)
        {
            Checks++;
            return Task.FromResult(blocked?HistoryBlock.Loading:HistoryBlock.None);
        }
    }

    [Theory]
    [InlineData("voice")]
    [InlineData("reel")]
    [InlineData("photo")]
    [InlineData("missed-call")]
    public async Task Review04VariableWindowsRecheckEveryIdentity(string kind)
    {
        using var db=new Store(Db);
        for(int seed=0;seed<25;seed++)
        {
            var rows=Rows(0,34+seed);
            int split=3+(seed*13)%(rows.Length-6);
            var extra=M(9001) with {Kind=kind,PhotoCount=kind=="photo"?3:0};
            Item[] truth=[..rows[..split],extra,..rows[split..]];
            var saved=Stopped(db,rows,4);
            var feed=new RangeReplay(truth,seed);
            var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
            Assert.True(done.State=="COMPLETED",$"seed {seed} stopped at {done.State}, {done.LastReview?.Reason}");
            Assert.True(feed.Moves>=3 && feed.Checks>=2);
            Assert.Equal(truth.Count(x=>!x.Event),done.Total);
            Assert.Equal(truth.Count(x=>x.Mine && !x.Event),done.Mine);
            Assert.True(db.AllKnown(done.Id,Keys(truth)) && db.MatchesTotals(done));
            Assert.False(db.Has(done.Id,M(10000).Key));
            Assert.Equal(kind=="voice"?1:0,done.Voices);
            Assert.Equal(kind=="reel"?1:0,done.Reels);
            Assert.Equal(kind=="photo"?3:0,done.Photos);
            Assert.Equal(kind=="missed-call"?1:0,done.Calls);
            Assert.Equal(0,done.Awaiting);
            Assert.Equal(0,done.Duplicates);
        }
    }

    [Fact]
    public async Task Review04PrefixCannotReappearAsInteriorInsertion()
    {
        using var db=new Store(Db);
        var small=F(2,3,true);
        var reordered=F(0,0,true,true,true) with {Rows=[M(2),M(1),M(3),M(4)]};
        var cp=await new Counter(new Fake(F(1,4,true),small,small,small,reordered),db,Fast(),_=>{})
            .Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(3,cp.Total);
        Assert.False(db.Has(cp.Id,M(1).Key));
        Assert.True(cp.Awaiting>0);
    }

    [Theory]
    [InlineData("reorder-extra")]
    [InlineData("reorder-original")]
    [InlineData("smaller")]
    [InlineData("older")]
    public async Task Review04StartupWindowsSurviveTwoResumes(string scenario)
    {
        using var db=new Store(Db);
        var original=F(0,5,true);
        var missing=original with {Rows=[M(0),M(1),M(3),M(4)]};
        var extra=original with {Rows=[M(0),M(1),M(8),M(3),M(4)]};
        using var cancel=new CancellationTokenSource();
        var held=await new Counter(new Fake(original,missing,extra),db,Fast(),p=>{
            if(p.Session.StartupExtra?.Length>0) cancel.Cancel();
        }).Run(Checkpoint.New(T),false,cancel.Token);
        Assert.Equal("CANCELLED",held.State);
        Assert.Equal(1,held.Awaiting);
        Assert.NotEmpty(db.Read(held.Id)!.StartupWindows!);
        var summary=Analytics.Compute(db,held,false).Summary;
        Assert.Null(summary.StartupWindows);
        Assert.Null(summary.StartupExtra);
        Assert.Null(summary.StartupPrefix);
        Assert.Equal(1,summary.Awaiting);
        var full=F(0,0,true,true,true) with {Rows=[..Rows(0,3),M(8),M(3),M(4)]};
        Frame view=scenario switch {
            "smaller"=>full with {Rows=full.Rows[1..],Top=false,Evidence=false},
            "older"=>original with {Rows=[M(9),..original.Rows]},
            "reorder-original"=>full with {Rows=[M(0),M(1),M(3),M(2),M(8),M(4)]},
            _=>full with {Rows=[..Rows(0,4),M(8),M(4)]}
        };
        var older=full with {Rows=[M(9),..full.Rows],Bottom=false};
        TimedHistory? feed=null;
        feed=new TimedHistory((_,_)=>scenario=="smaller" && feed!.Moves.Count>0?full:view);
        var cp=await new Counter(feed,db,feed.Control,_=>{}).Run(db.Read(held.Id)!,false,default);
        if(scenario=="smaller") Assert.Single(feed.Moves);
        if(scenario!="smaller")
        {
            Assert.Equal("STALLED",cp.State);
            Assert.True(cp.Awaiting>0);
            Assert.Equal(0,cp.Total);
            var bottom=full with {Top=false,Evidence=false};
            var next=scenario=="older"?new Fake(bottom,bottom,bottom,bottom,older):new Fake(full);
            cp=await new Counter(next,db,Fast(),_=>{}).Run(db.Read(cp.Id)!,false,default);
        }
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(scenario=="older"?7:6,cp.Total);
        Assert.True(db.AllKnown(cp.Id,Keys(full.Rows)));
        Assert.Equal(0,cp.Awaiting);
        Assert.Equal(0,cp.Duplicates);
    }

    [Fact]
    public async Task Review04HeightChangesCannotShortenAQuietWait()
    {
        using var db=new Store(Db);
        var full=F(0,9,true,true,true);
        var feed=new TimedHistory((ms,n)=>ms>=90000?full:full with {Height=100+n,Evidence=false});
        var cp=await new Counter(feed,db,feed.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(9,cp.Total);
        Assert.True(cp.History!.WaitMs>=80000);
    }

    [Fact]
    public async Task Review04ZeroRowAnchorCannotRenewTheWaitBudget()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,8),4) with {State="CANCELLED"};
        var full=F(0,8,true,true,true);
        int clear=0;
        var feed=new TimedHistory((ms,_)=>ms>=55000 && ++clear<=3 || ms>=125000 ? full:full with {Busy=true});
        var cp=await new Counter(feed,db,feed.Control,_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.InRange(cp.History!.WaitMs,105000,108000);
        Assert.Equal(8,cp.Total);
    }

    [Fact]
    public async Task Review04StartupCutoffScrolledOutByNewMessages()
    {
        using var db=new Store(Db);
        var start=db.Save(Checkpoint.New(T) with {StartTip=M(4).Key,StartupPrefix=Keys(Rows(0,5)),State="CANCELLED"});
        TimedHistory? sim=null;
        sim=new TimedHistory((_,_)=>sim!.Moves.Count==0?F(5,5,true):F(0,7,false,true,true));
        var done=await new Counter(sim,db,sim.Control,_=>{}).Run(start,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(5,done.Total);
        Assert.Equal("careful",Assert.Single(sim.Moves).Action);
        Assert.False(db.Has(done.Id,M(5).Key));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Review04SimultaneousPendingAndRendering(bool narrow)
    {
        using var db=new Store(Db);
        var saved=F(0,5,true);
        var insertion=saved with {Rows=[M(0),M(1),M(7),M(2),M(3),M(4)]};
        var gap=insertion with {Gaps=[new("id2","id8","id3")],Busy=true};
        using var cancel=new CancellationTokenSource();
        var stop=await new Counter(new Fake(saved,saved,saved,insertion,gap),db,Fast(),p=>{
            if(p.Session.Rendering!=null) cancel.Cancel();
        }).Run(Checkpoint.New(T),false,cancel.Token);
        Assert.Equal(2,stop.Awaiting);
        var full=F(0,0,true,true,true) with {Rows=[M(0),M(1),M(7),M(2),M(8),M(3),M(4)]};
        var tip=F(0,0,true) with {Rows=full.Rows[3..]};
        var edge=F(0,0,false,true,true) with {Rows=full.Rows[..4]};
        var feed=narrow?new Fake(tip,tip,tip,edge,edge,edge,edge,full):new Fake(full);
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(db.Read(stop.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(7,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.True(db.AllKnown(done.Id,Keys(full.Rows)));
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(true,false)]
    [InlineData(false,true)]
    [InlineData(true,true)]
    public async Task Review04GapNextToUncommittedNeighbour(bool replacement,bool unsavedLeft)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4));
        var missing=F(0,0,true,true,true) with {Rows=[M(0),M(1),M(8),M(9),M(2),M(3)]};
        var left=unsavedLeft?"id8":"id1";
        var right=unsavedLeft?"id2":"id9";
        var input=replacement ? missing with {Transient=[[left,"id7",right]]} :
            missing with {Busy=true,Gaps=[new(left,"id7",right)]};
        using var cancel=new CancellationTokenSource();
        var held=await new Counter(new Fake(input),db,Fast(),p=>{
            if(unsavedLeft && p.Session.Rendering!=null)cancel.Cancel();
        }).Run(saved,false,cancel.Token);
        Assert.Equal(unsavedLeft?"CANCELLED":"STALLED",held.State);
        Assert.NotNull(db.Read(held.Id)!.Rendering);
        var blocked=await new Counter(new Fake(missing),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("STALLED",blocked.State);
        Assert.Equal(4,blocked.Total);
        var full=missing with {Rows=unsavedLeft?[M(0),M(1),M(8),M(7),M(9),M(2),M(3)]:
            [M(0),M(1),M(7),M(8),M(9),M(2),M(3)]};
        var done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(7,done.Total);
        Assert.Equal(0,done.Awaiting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Review04DelayedSavedEndpointsAcrossTwoWindows(bool newest)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,20),4);
        TimedHistory? sim=null;
        sim=new TimedHistory((ms,n)=>sim!.Moves.Count==0? F(10,newest && ms<90000 ? 9:10,true):
            !newest && ms<90000 ? F(1,11,false,true,true):F(0,12,false,true,true));
        var done=await new Counter(sim,db,sim.Control,_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(20,done.Total);
        Assert.Equal(0,done.Duplicates);
        var move=Assert.Single(sim.Moves);
        if(newest) Assert.True(move.At>=90000);
        Assert.True(done.History!.WaitMs>80000);
    }

    sealed class PauseDuringCheck(ScanControl control,Frame rows,int check) : IConversationAdapter,IHistoryGuard
    {
        public int Reads,AtPause,Checks;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)
        {
            Reads++;
            return Task.FromResult(AtPause>0 ? rows with {Rows=[..rows.Rows,M(9)]} : rows);
        }
        public Task MoveAsync(string thread,string action,CancellationToken ct)=>throw new InvalidOperationException();
        public Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)
        {
            if(++Checks==check) {AtPause=Reads;control.Paused=true;}
            return Task.FromResult(HistoryBlock.None);
        }
    }

    [Theory]
    [InlineData("startup")]
    [InlineData("finish")]
    [InlineData("review")]
    [InlineData("update")]
    public async Task Review04PauseDuringGuardRequiresNewRead(string mode)
    {
        using var db=new Store(Db);
        var control=Fast();
        var start=mode switch {
            "review"=>Stopped(db,Rows(0,6)),
            "update"=>Stopped(db,Rows(0,5)) with {State="COMPLETED"},
            _=>Checkpoint.New(T)
        };
        var feed=new PauseDuringCheck(control,F(0,6,true,true,true),mode=="finish"?2:1);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var run=new Counter(feed,db,control,_=>{}).Run(start,false,timeout.Token,mode=="update");
        try
        {
            while(!control.PauseAcknowledged && !run.IsCompleted) await Task.Delay(5,timeout.Token);
            Assert.True(control.PauseAcknowledged);
            Assert.Equal(mode=="finish"?6:start.Total,db.Read(start.Id)!.Total);
        }
        finally { control.Paused=false; }
        var done=await run;
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(6,done.Total);
        Assert.True(feed.Reads>feed.AtPause);
        Assert.False(db.Has(done.Id,M(9).Key));
        Assert.Equal(0,done.Duplicates);
    }
}
