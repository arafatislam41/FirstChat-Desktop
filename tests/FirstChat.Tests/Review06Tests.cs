using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    // Each view stays mounted until a navigation command. A guard rejection
    // can replace it without a move, just as a delayed render would.
    sealed class ChangingViews(Func<int,int,Frame> view,Func<int,int,HistoryBlock>? guard=null)
        : IConversationAdapter,IHistoryGuard
    {
        public readonly List<string> Moves=[];
        public int Checks,Reads;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)
        {
            if(++Reads>600) throw new InvalidOperationException("Unbounded read");
            return Task.FromResult(view(Moves.Count,Checks));
        }
        public Task MoveAsync(string thread,string action,CancellationToken ct)
        {
            Moves.Add(action);
            return Task.CompletedTask;
        }
        public Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)
        {
            var value=guard?.Invoke(Moves.Count,Checks) ?? HistoryBlock.None;
            Checks++;
            return Task.FromResult(value);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Review06WalkToFirstUnfinishedWindow(bool openInMiddle)
    {
        using var db=new Store(Db);
        var partial=F(0,0,true) with {Rows=[M(0),M(1),M(3)],Gaps=[new("id1","id2","id3")],Busy=true};
        using var stop=new CancellationTokenSource();
        var first=await new Counter(new Fake(partial),db,Fast(),p=>{
            if(p.Session.Rendering!=null) stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Null(first.StartupPrefix);
        Assert.Equal(M(3).Key,first.StartTip);
        var feed=new ChangingViews((step,_)=>{
            if(openInMiddle && step==0) return F(5,4);
            int offset=Math.Max(0,4-step+(openInMiddle?1:0));
            return F(offset,4,offset==4,offset==0,offset==0);
        });
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(db.Read(first.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(4,done.Total);
        Assert.True(db.AllKnown(done.Id,Keys(Rows(0,4))));
        Assert.False(db.Has(done.Id,M(4).Key));
        if(openInMiddle) Assert.Equal("latest",feed.Moves[0]);
    }

    [Theory]
    [InlineData("gap")]
    [InlineData("replacement")]
    [InlineData("edge")]
    public async Task Review06RightClipWithoutSharedRowSurvivesBackup(string kind)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4),2);
        var gap=kind switch {
            "gap"=>F(0,0,false,true) with {Rows=[M(0),M(1),M(8)],Gaps=[new("id1","id7","id8")],Busy=true},
            "replacement"=>F(0,0,false,true) with {Rows=[M(0),M(1),M(6),M(8)],Transient=[["id1","id7","id8"]]},
            _=>F(0,2,false,true) with {Gaps=[new("id1","id7",null)],Busy=true}
        };
        var feed=new ChangingViews((step,_)=>step==0?F(2,2,true):gap);
        using var cancel=new CancellationTokenSource();
        var held=await new Counter(feed,db,Fast(),p=>{
            if(p.Session.History?.Retries>0) cancel.Cancel();
        }).Run(start,false,cancel.Token);
        Assert.Equal("CANCELLED",held.State);
        var copyPath=Path.Combine(folder,"review.fchistory");
        db.BackupHistory(copyPath);
        using var copy=new Store(Path.Combine(folder,"copy.db"));
        copy.RestoreHistory(copyPath);
        var reopened=copy.Read(held.Id)!;
        Assert.NotNull(reopened.Rendering);
        if(kind!="edge") Assert.Contains(reopened.Rendering,g=>g.Unplaced && g.Right==M(8).Key);
        if(kind=="replacement") Assert.Equal(M(6).Key,Assert.Single(reopened.Rendering).Replacement);
        var missing=F(0,4,true,true,true);
        var wrong=await new Counter(new Fake(missing),copy,Fast(),_=>{}).Run(reopened,false,default);
        Assert.Equal("STALLED",wrong.State);
        Assert.Equal(4,wrong.Total);
        var full=missing with {Rows=[M(0),M(1),M(6),M(7),M(8),M(2),M(3)]};
        var done=await new Counter(new Fake(full),copy,Fast(),_=>{}).Run(copy.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(7,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.Equal(0,done.Duplicates);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Review06HiddenEndpointDoesNotAdmitOutsideNeighbours(bool newest)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(2,4),2);
        var first=newest?F(2,4,true):F(4,2,true);
        var gap=newest
            ? F(0,0) with {Rows=[M(3),M(4),M(6)],Gaps=[new("id4","id5","id6")],Busy=true}
            : F(0,0) with {Rows=[M(0),M(1),M(3),M(4)],Gaps=[new("id1","id2","id3")],Busy=true};
        using var cancel=new CancellationTokenSource();
        var held=await new Counter(new Fake(first,first,gap),db,Fast(),p=>{
            if(p.Session.History?.Retries>0)cancel.Cancel();
        }).Run(start,false,cancel.Token);
        var reopened=db.Read(held.Id)!;
        Assert.Equal("CANCELLED",reopened.State);
        Assert.DoesNotContain(M(newest?6:1).Key,reopened.Review!);
        var full=F(0,7,true,true,true);
        var done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(reopened,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(6,done.Total);
        Assert.True(db.AllKnown(done.Id,Keys(Rows(0,6))));
        Assert.False(db.Has(done.Id,M(6).Key));
    }

    [Fact]
    public async Task Review06RightEdgeCanRecoverWithoutRemountingCutoff()
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4),2);
        var bottom=F(1,3,true);
        var gap=F(0,2,false,true) with {Busy=true,Gaps=[new("id1","id7",null)]};
        var fixedEdge=F(0,0,false,true,true) with {Rows=[M(0),M(1),M(7),M(2)]};
        var done=await new Counter(new Fake(bottom,bottom,gap,fixedEdge),db,Fast(),_=>{})
            .Run(start,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(5,done.Total);
        Assert.True(db.Has(done.Id,M(7).Key));
        Assert.Equal(0,done.Awaiting);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Review06DisjointGapBeyondHiddenEndpointStaysOut(bool newest)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(3,4),2);
        var bottom=F(4,3,true);
        var partial=newest
            ? F(0,0) with {Rows=[M(4),M(5),M(7),M(9)],Gaps=[new("id5","id6","id7"),new("id7","id8","id9")],Busy=true}
            : F(0,0) with {Rows=[M(0),M(2),M(4),M(5)],Gaps=[new("id0","id1","id2"),new("id2","id3","id4")],Busy=true};
        using var cancel=new CancellationTokenSource();
        var stopped=await new Counter(new Fake(bottom,bottom,partial),db,Fast(),p=>{
            if(p.Session.History?.Retries>0)cancel.Cancel();
        }).Run(start,false,cancel.Token);
        var reopened=db.Read(stopped.Id)!;
        Assert.Equal("CANCELLED",reopened.State);
        Assert.Empty(reopened.Review!);
        Assert.Null(reopened.Rendering);
        var result=await new Counter(new Fake(F(0,10,true,true,true)),db,Fast(),_=>{}).Run(reopened,false,default);
        Assert.Equal("COMPLETED",result.State);
        Assert.Equal(7,result.Total);
        Assert.False(db.Has(result.Id,M(7).Key));
    }

    [Theory]
    [InlineData("resume")]
    [InlineData("startup")]
    [InlineData("transient")]
    public async Task Review06ArrivalGapsStayOutsideCutoff(string kind)
    {
        using var db=new Store(Db);
        var start=kind=="startup"?Checkpoint.New(T) with {
            StartTip=M(4).Key,Rendering=[new RenderGap("id1","id2","id3").AsKeys()]
        } : Stopped(db,Rows(1,4),2) with {State="CANCELLED"};
        var bottom=F(7,4,true);
        var bad=kind=="transient"?bottom with {Transient=[["id8","id14","id9"]]}:
            bottom with {Busy=true,GapOnly=true,Gaps=[new("id8","id14","id9")]};
        var arrived=bottom with {Rows=[M(7),M(8),M(14),M(9),M(10)]};
        int reads=0;
        var feed=new ChangingViews((step,_)=>++reads==1?bad:step==0?arrived:
            step==1 && kind!="startup"?F(3,6):F(0,6,false,true,true));
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(start,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(5,done.Total);
        Assert.Null(done.Rendering);
        Assert.False(db.Has(done.Id,M(14).Key));
        Assert.False(db.Has(done.Id,M(5).Key));
    }

    [Theory]
    [InlineData("inside")]
    [InlineData("outside")]
    [InlineData("replacement")]
    public async Task Review06UnlocatedGapWaitsForOldestBeforeAssigningSide(string kind)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(3,4),2);
        var bottom=F(4,3,true);
        var gap=kind=="replacement"
            ? F(0,0) with {Rows=[M(0),M(2),M(4),M(5)],Transient=[["id0","id1","id4"]]}
            : F(0,0) with {Rows=[M(0),M(4),M(5)],Busy=true,Gaps=[new("id0","id1","id4")]};
        using var cancel=new CancellationTokenSource();
        var held=await new Counter(new Fake(bottom,bottom,gap),db,Fast(),p=>{
            if(p.Session.History?.Retries>0)cancel.Cancel();
        }).Run(start,false,cancel.Token);
        Assert.Equal("CANCELLED",held.State);
        var saved=db.Read(start.Id)!;
        Assert.NotNull(saved.Rendering);
        Assert.DoesNotContain(M(0).Key,saved.Review!);
        var missing=await new Counter(new Fake(F(3,4,true,true,true)),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",missing.State);
        Assert.Equal(4,missing.Total);
        var actual=kind switch {
            "inside"=>F(0,0,true,true,true) with {Rows=[M(3),M(0),M(1),M(4),M(5),M(6)]},
            "replacement"=>F(0,7,true,true,true),
            _=>F(0,0,true,true,true) with {Rows=[M(0),M(1),..Rows(3,4)]}
        };
        var done=await new Counter(new Fake(actual),db,Fast(),_=>{}).Run(db.Read(start.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(actual.Rows.Length,done.Total);
        Assert.True(db.AllKnown(start.Id,Keys(actual.Rows)));
        Assert.Equal(0,done.Awaiting);
    }

    [Theory]
    [InlineData(6)]
    [InlineData(10)]
    public async Task Review06ResizesAwayFromTopCannotExhaustOrdinaryMoves(int period)
    {
        using var db=new Store(Db);
        var sim=new TimedHistory((ms,n)=>ms>=90000?F(0,6,false,true,true):
            F(2,6,n<=3) with {Height=100+n/period});
        var control=sim.Control;
        control.Interval=100;
        var done=await new Counter(sim,db,control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.True(done.History!.WaitMs>65000);
        Assert.Equal(8,done.Total);
    }

    [Theory]
    [InlineData("top")]
    [InlineData("transient")]
    public async Task Review06OpenAwayFromBottom(string kind)
    {
        using var db=new Store(Db);
        var first=kind=="top"?F(0,2,false,true):F(6,4) with {Transient=[["id7","id12","id8"]]};
        var feed=new ChangingViews((step,_)=>step==0?first:F(0,4,true,true,true));
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(Stopped(db,Rows(0,4),2),false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal("latest",Assert.Single(feed.Moves));
        Assert.Equal(4,done.Total);
    }

    [Theory]
    [InlineData("voice")]
    [InlineData("extra")]
    [InlineData("gone")]
    public async Task Review06ClippedRepairNeedsFreshEdge(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4),2);
        var edge=F(0,2,false,true,true);
        var feed=new ChangingViews((step,checks)=>step switch {
            0=>F(0,0,true) with {Rows=[M(9),M(2),M(3)]},
            1=>F(0,0) with {Rows=[M(8),M(9),M(2)]},
            _ when checks==0=>edge with {Rows=[M(0),M(1),M(8)]},
            _ when mode=="voice"=>edge with {Rows=[M(0),M(1),M(8) with {Kind="voice"}]},
            _ when mode=="extra"=>edge with {Rows=[M(0),M(1),M(7),M(8)]},
            _=>edge
        },(_,checks)=>checks==0?HistoryBlock.Recheck:HistoryBlock.None);
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(mode=="gone"?"STALLED":"COMPLETED",done.State);
        Assert.Equal(mode=="gone"?4:mode=="extra"?7:6,done.Total);
        Assert.Equal(mode=="voice"?1:0,done.Voices);
        Assert.Equal(mode!="gone",db.Has(done.Id,M(8).Key));
    }

    [Theory]
    [InlineData("recheck")]
    [InlineData("changed")]
    [InlineData("overlap")]
    [InlineData("sender")]
    public async Task Review06UpdateChecksEveryWindow(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4)) with {State="COMPLETED"};
        var feed=new ChangingViews((step,checks)=>{
            var f=step==0?F(6,4,true):F(1,7);
            if(step==0 && checks>0 && mode=="recheck") f.Rows[2]=M(8) with {Kind="voice"};
            if(step>0 && mode=="overlap") f.Rows[^2]=M(6) with {Kind="voice"};
            if(step>0 && mode=="sender") f.Rows[^1]=M(7) with {Mine=true};
            return f;
        },(step,checks)=>step!=0 || checks!=0 ? HistoryBlock.None :
            mode=="changed"?HistoryBlock.Changed:mode=="recheck"?HistoryBlock.Recheck:HistoryBlock.None);
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default,true);
        bool rejected=mode is "sender" or "changed";
        Assert.Equal(rejected?"STALLED":"COMPLETED",done.State);
        Assert.Equal(rejected?4:10,db.Read(saved.Id)!.Total);
        Assert.Equal(rejected?0:1,done.Voices);
        if(mode=="changed") Assert.Empty(feed.Moves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Review06KnownGapCannotClearOnHardChange(bool pause)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4)) with {State="CANCELLED",Rendering=[new RenderGap("id0","id1","id2").AsKeys()]};
        ScanControl? control=null;
        control=new ScanControl {Delay=(_,_)=>{control!.Paused=false;return Task.CompletedTask;}};
        var feed=new ChangingViews((_,_)=>F(0,4,true,true,true),(_,checks)=>{
            if(checks>0) return HistoryBlock.None;
            control.Paused=pause;
            return HistoryBlock.Changed;
        });
        var done=await new Counter(feed,db,control,_=>{}).Run(start,false,default);
        Assert.Equal("STALLED",done.State);
        Assert.Equal(HistoryBlock.Changed,done.History!.Reason);
        Assert.NotNull(db.Read(done.Id)!.Rendering);
    }

    [Theory]
    [InlineData("pause")]
    [InlineData("changed")]
    [InlineData("recheck")]
    public async Task Review06ThreeWindowUpdateGuardsMiddleBeforeMoving(string mode)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4)) with {State="COMPLETED"};
        ScanControl? control=null;
        control=new ScanControl {Delay=(_,_)=>{control!.Paused=false;return Task.CompletedTask;}};
        bool invalidated=false;
        var feed=new ChangingViews((step,_)=>{
            var frame=step switch {0=>F(10,5,true),1=>F(6,6),_=>F(1,7)};
            if(step==1 && invalidated) frame.Rows[3]=M(9) with {Kind="voice"};
            return frame;
        },(step,_)=>{
            if(step!=1 || invalidated) return HistoryBlock.None;
            invalidated=true;
            control.Paused=mode=="pause";
            return mode switch {"pause"=>HistoryBlock.None,"changed"=>HistoryBlock.Changed,_=>HistoryBlock.Recheck};
        });
        var cp=await new Counter(feed,db,control,_=>{}).Run(start,false,default,true);
        Assert.True(invalidated);
        Assert.Equal(mode=="changed"?"STALLED":"COMPLETED",cp.State);
        Assert.Equal(mode=="changed"?4:15,db.Read(start.Id)!.Total);
        Assert.Equal(mode=="changed"?0:1,cp.Voices);
        Assert.Equal(0,cp.Duplicates);
        if(mode=="changed") Assert.Single(feed.Moves);
    }
}
