using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    sealed class ChangedRepair(Frame first,Frame next) : IConversationAdapter,IHistoryGuard
    {
        int checks;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)=>Task.FromResult(checks==0?first:next);
        public Task MoveAsync(string thread,string action,CancellationToken ct)=>throw new InvalidOperationException("Unexpected move");
        public Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)=>
            Task.FromResult(++checks==1?HistoryBlock.Recheck:HistoryBlock.None);
    }

    [Theory]
    [InlineData("voice")]
    [InlineData("disappeared")]
    [InlineData("sender")]
    [InlineData("restore")]
    [InlineData("cancel")]
    public async Task Review05RecheckCannotDropRepairObligations(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,5));
        var waiting=F(0,5,true,true,true) with {Busy=true,Gaps=[new("id1","id8","id2")]};
        var held=await new Counter(new Fake(waiting),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.NotNull(held.Rendering);
        var full=F(0,0,true,true,true) with {Rows=[M(0),M(1),M(8),..Rows(2,3)]};
        var changed=mode switch {
            "voice"=>full with {Rows=[M(0),M(1),M(8) with {Kind="voice"},..Rows(2,3)]},
            "sender"=>full with {Rows=[M(0),M(1),M(8) with {Sender="Sample",Mine=false},..Rows(2,3)]},
            "disappeared"=>F(0,5,true,true,true),
            _=>full with {Block=HistoryBlock.Restore}
        };
        using var stop=new CancellationTokenSource();
        var control=new ScanControl {Delay=(ms,ct)=>{
            if(mode=="cancel" && ms==150) stop.Cancel();
            return Task.CompletedTask;
        }};
        var cp=await new Counter(new ChangedRepair(full,changed),db,control,_=>{})
            .Run(db.Read(held.Id)!,false,stop.Token);
        if(mode=="voice")
        {
            Assert.Equal("COMPLETED",cp.State);
            Assert.Equal(1,cp.Voices);
        }
        else
        {
            Assert.Equal(mode=="cancel"?"CANCELLED":"STALLED",cp.State);
            var still=db.Read(cp.Id)!;
            Assert.Equal(5,still.Total);
            Assert.Equal(saved.OrderWindows,still.OrderWindows);
            Assert.NotNull(still.Rendering);
            Assert.False(db.Has(cp.Id,M(8).Key));
            cp=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(still,false,default);
        }
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(6,cp.Total);
        Assert.Equal(0,cp.Awaiting);
        Assert.Equal(0,cp.Duplicates);
        Assert.Equal(1,cp.Recovered);
        Assert.True(db.AllKnown(cp.Id,Keys(full.Rows)));
    }

    sealed class MutatingGuard(string mode) : IConversationAdapter,IHistoryGuard
    {
        public int Checks,Reads,ReadsAtChange,Moves;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)
        {
            Reads++;
            var full=F(0,8,true,true,true);
            if(mode=="range") return Task.FromResult(Moves==0?F(3,5,true):F(0,5,false,true,true));
            if(ReadsAtChange>0 && mode=="header") return Task.FromResult(full with {Evidence=false});
            if(ReadsAtChange>0 && mode=="voice")
                full=full with {Rows=[..Rows(0,4),M(4) with {Kind="voice"},..Rows(5,3)]};
            if(ReadsAtChange>0) full=full with {Rows=[..full.Rows,M(20)]};
            return Task.FromResult(full);
        }
        public Task MoveAsync(string thread,string action,CancellationToken ct)
        {
            Moves++;
            return Task.CompletedTask;
        }
        public Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)
        {
            Checks++;
            if(mode=="navigation") return Task.FromResult(HistoryBlock.Changed);
            if(mode=="storm" || Checks==(mode is "header" or "finish"?2:1))
            {
                ReadsAtChange=Reads;
                return Task.FromResult(HistoryBlock.Recheck);
            }
            return Task.FromResult(HistoryBlock.None);
        }
    }

    [Theory]
    [InlineData("voice")]
    [InlineData("update")]
    [InlineData("finish")]
    [InlineData("range")]
    [InlineData("storm")]
    [InlineData("header")]
    [InlineData("navigation")]
    public async Task Review05BoundedGuardRetry(string mode)
    {
        using var db=new Store(Db);
        var start=mode switch {
            "range"=>Stopped(db,Rows(0,8)),
            "update"=>Stopped(db,Rows(0,6)) with {State="COMPLETED"},
            _=>Checkpoint.New(T)
        };
        var feed=new MutatingGuard(mode);
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(start,false,default,mode=="update");
        if(mode is "navigation" or "storm" or "header")
        {
            Assert.Equal("STALLED",done.State);
            Assert.Equal(mode=="header"?8:0,done.Total);
            Assert.Equal(mode=="navigation"?1:mode=="storm"?4:2,feed.Checks);
            return;
        }
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(8,done.Total);
        Assert.Equal(0,done.Duplicates);
        Assert.Equal(mode=="voice"?1:0,done.Voices);
        Assert.True(feed.Reads>feed.ReadsAtChange);
        Assert.True(db.AllKnown(done.Id,Keys(Rows(0,8))));
        Assert.False(db.Has(done.Id,M(20).Key));
        if(mode=="finish") Assert.True(feed.Reads-feed.ReadsAtChange>=6);
        if(mode=="range") Assert.Equal(1,feed.Moves);
    }

    [Fact]
    public async Task Review05FirstFrameGapCutoffDisplacedBeforeFirstCleanRead()
    {
        using var db=new Store(Db);
        var full=F(0,8,true,true,true);
        var partial=full with {Rows=[..Rows(0,3),..Rows(4,4)],Gaps=[new("id2","id3","id4")],Busy=true};
        using var stop=new CancellationTokenSource();
        var held=await new Counter(new Fake(partial),db,Fast(),p=>{
            if(p.Session.Rendering!=null) stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Equal("CANCELLED",held.State);
        Assert.Null(held.StartupPrefix);
        Assert.Equal(M(7).Key,held.StartTip);
        TimedHistory? feed=null;
        feed=new TimedHistory((ms,_)=>feed!.Moves.Count==0?F(9,8,true):
            ms<35000 ? F(1,6) : F(0,10,false,true,true));
        var done=await new Counter(feed,db,feed.Control,_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(8,done.Total);
        Assert.True(db.AllKnown(done.Id,Keys(full.Rows)));
        Assert.False(db.Has(done.Id,M(8).Key));
        Assert.Equal("careful",Assert.Single(feed.Moves).Action);
        Assert.Equal(0,done.Awaiting);
    }

    [Fact]
    public async Task Review05ContradictionDoesNotIntroduceUnorderedRequiredIds()
    {
        using var db=new Store(Db);
        var first=F(0,5,true);
        var extra=first with {Rows=[M(0),M(1),M(8),M(3),M(4)]};
        var invalid=first with {Rows=[M(0),M(9),M(1),M(3),M(2),M(4)]};
        var held=await new Counter(new Fake(first,extra,invalid),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        var saved=db.Read(held.Id)!;
        Assert.Equal("STALLED",saved.State);
        Assert.True(saved.StartupConflict);
        Assert.Equal(0,saved.Total);
        Assert.Equal(Keys(first.Rows),saved.StartupPrefix);
        Assert.Equal(Keys(extra.Rows),Assert.Single(saved.StartupWindows!));
        Assert.Equal(M(8).Key,Assert.Single(saved.StartupExtra!));
        var wrong=F(0,0,true,true,true) with {Rows=[..Rows(0,4),M(8),M(4)]};
        var again=await new Counter(new Fake(wrong),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",again.State);
        var clean=wrong with {Rows=[..Rows(0,3),M(8),M(3),M(4)]};
        var done=await new Counter(new Fake(clean),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(6,done.Total);
        Assert.False(db.Has(done.Id,M(9).Key));
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    [InlineData("both")]
    [InlineData("recycled")]
    [InlineData("adjacent")]
    [InlineData("reversed")]
    public async Task Review05ClippedAndChainedGapsSurviveTwoInterruptions(string mode)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4));
        bool chain=mode is "adjacent" or "reversed";
        RenderGap[] pair=[new("id1","id7","id8"),new("id7","id8","id2")];
        var bad=F(0,4,true,true,true);
        var gap=mode switch {
            "left"=>F(0,0,true) with {Rows=[M(6),M(2),M(3)],Gaps=[new("id6","id7","id2")],Busy=true},
            "right"=>F(0,0) with {Rows=[M(0),M(1),M(8)],Gaps=[new("id1","id7","id8")],Busy=true},
            "both"=>F(0,0,true) with {Rows=[M(6),M(8),M(2),M(3)],Gaps=[new("id6","id7","id8")],Busy=true},
            "recycled"=>F(0,0,true) with {Rows=[M(6),M(8),M(2),M(3)],Transient=[["id6","id7","id2"]]},
            _=>bad with {Busy=true,Gaps=mode=="adjacent"?pair:pair.Reverse().ToArray()}
        };
        using var cancel=new CancellationTokenSource();
        var feed=mode=="right"?new Fake(F(1,3,true),F(1,3,true),gap):new Fake(gap);
        var first=await new Counter(feed,db,Fast(),p=>{
            if(p.Session.History?.Retries>0)cancel.Cancel();
        }).Run(start,false,cancel.Token);
        Assert.Equal("CANCELLED",first.State);
        var original=db.Read(first.Id)!;
        Assert.Equal(chain?2:1,original.Rendering?.Length??0);
        Assert.Equal(4,original.Total);
        var incomplete=chain?bad:bad with {Rows=[M(0),M(1),M(6),M(8),M(2),M(3)]};
        var held=await new Counter(new Fake(incomplete),db,Fast(),_=>{}).Run(original,false,default);
        Assert.Equal("STALLED",held.State);
        Assert.Equal(4,held.Total);
        Assert.NotNull(db.Read(held.Id)!.Rendering);
        var ready=bad with {Rows=[M(0),M(1),M(6),M(7),M(8),M(2),M(3)]};
        var done=await new Counter(new Fake(ready),db,Fast(),_=>{}).Run(db.Read(first.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(7,done.Total);
        Assert.True(db.AllKnown(done.Id,Keys(ready.Rows)));
        Assert.Equal(0,done.Duplicates);
        Assert.Equal(0,done.Awaiting);
    }

    [Theory]
    [InlineData("transient")]
    [InlineData("middle-transient")]
    [InlineData("delayed")]
    [InlineData("healthy")]
    public async Task Review05SeekPastArrivalsWithoutSkippingCutoff(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,20),4);
        var arrivals=F(22,10,true);
        if(mode=="transient") arrivals=arrivals with {Transient=[["id24","id99","id25"]]};
        var late=F(15,0) with {Rows=[..Rows(15,4),..Rows(20,5)]};
        TimedHistory? feed=null;
        feed=new TimedHistory((ms,n)=>(feed!.Moves.Count-(mode=="middle-transient"?1:0)) switch {
            -1=>F(30,10,true),
            0=>mode=="middle-transient"?arrivals with {Bottom=false,Transient=[["id24","id99","id25"]]}:arrivals,
            1=>mode=="delayed" && ms<90000?late:F(15,10),
            _=>F(0,16,false,true,true)
        });
        var done=await new Counter(feed,db,feed.Control,_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(20,done.Total);
        Assert.Equal(mode=="middle-transient"?3:2,feed.Moves.Count);
        Assert.Equal("older",feed.Moves[0].Action);
        if(mode=="delayed") Assert.True(feed.Moves[1].At>=90000);
        else Assert.Equal(0,done.History!.Retries);
        Assert.False(db.Has(done.Id,M(20).Key));
        Assert.False(db.Has(done.Id,M(99).Key));
    }

    [Fact]
    public async Task Review05AdjacentSlotsRequireOrderAcrossBackup()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,6));
        var pending=F(0,6,true,true,true) with {Busy=true,Gaps=[
            new("id8","id9","id3"),new("id2","id7","id8"),new("id7","id8","id9")]};
        var held=await new Counter(new Fake(pending),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(3,held.Rendering?.Length??0);
        var file=Path.Combine(folder,"pending.fchistory");
        Assert.Equal(1,db.BackupHistory(file));
        using var copy=new Store(Path.Combine(folder,"copy.db"));
        Assert.Equal(1,copy.RestoreHistory(file));
        var wrong=F(0,0,true,true,true) with {Rows=[..Rows(0,3),M(8),M(7),M(9),..Rows(3,3)]};
        var stopped=await new Counter(new Fake(wrong),copy,Fast(),_=>{}).Run(copy.Read(held.Id)!,false,default);
        Assert.Equal("STALLED",stopped.State);
        Assert.Equal(6,stopped.Total);
        Assert.Equal(ReviewStop.Loading,stopped.LastReview?.Reason);
        Assert.Equal(saved.OrderWindows,stopped.OrderWindows);
        Assert.True(held.Rendering!.SequenceEqual(stopped.Rendering!));
        var right=wrong with {Rows=[..Rows(0,3),..Rows(7,3),..Rows(3,3)]};
        var done=await new Counter(new Fake(right),copy,Fast(),_=>{}).Run(copy.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(9,done.Total);
        Assert.Equal(0,done.Duplicates);
        Assert.Equal(0,done.Awaiting);
        Assert.True(done.OrderWindows>saved.OrderWindows && copy.AllKnown(done.Id,Keys(right.Rows)));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(10)]
    public async Task Review05PeriodicResizeWaitsForTop(int period)
    {
        using var db=new Store(Db);
        var full=F(0,6,true,true,true);
        var sim=new TimedHistory((ms,n)=>ms>=90000?full:full with {Evidence=false,Height=100+n/period});
        var ctrl=sim.Control;
        ctrl.Interval=100;
        var cp=await new Counter(sim,db,ctrl,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.True(cp.History!.WaitMs>65000);
        Assert.Equal(6,cp.Total);
    }
}
