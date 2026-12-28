using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    // Virtual time is charged only by the counter's requested delays.
    sealed class TimedHistory(Func<long,int,Frame> read) : IConversationAdapter
    {
        public long Ms;
        public int Reads;
        public readonly List<(long At,string Action)> Moves=[];
        public ScanControl Control => new() { Interval=330, Delay=(ms,ct)=>{
            ct.ThrowIfCancellationRequested();
            Ms+=ms;
            return Task.CompletedTask;
        }};
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)
        {
            if(++Reads>500) throw new InvalidOperationException("Unbounded retry");
            return Task.FromResult(read(Ms,Reads));
        }
        public Task MoveAsync(string thread,string action,CancellationToken ct)
        {
            Moves.Add((Ms,action));
            return Task.CompletedTask;
        }
    }

    [Theory]
    [InlineData(5)]
    [InlineData(20)]
    [InlineData(45)]
    [InlineData(90)]
    public async Task HistoryLoadingGapWaitsForActualMessage(int seconds)
    {
        using var db=new Store(Db);
        var full=F(0,8,true,true,true);
        var gap=full with {Busy=true,Gaps=[new("id2","id3","id4")],Rows=[..Rows(0,3),..Rows(4,4)]};
        var later=full with {Rows=[..full.Rows,M(8)]};
        var sim=new TimedHistory((ms,_)=>ms<seconds*1000?gap:later);
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(8,cp.Total);
        Assert.True(db.Has(cp.Id,M(3).Key));
        Assert.False(db.Has(cp.Id,M(8).Key));
        Assert.Empty(sim.Moves);
        Assert.Equal(0,cp.Awaiting);
        Assert.Equal(0,cp.Duplicates);
    }

    [Fact]
    public async Task HistoryLoadingReviewWaitsThroughNinetySecondsOfBusy()
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,7));
        var full=F(0,7,true,true,true);
        var sim=new TimedHistory((ms,_)=>ms<90000?full with { Busy=true }:full);
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(start,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(7,cp.Total);
        Assert.Empty(sim.Moves);
    }

    [Fact]
    public async Task HistoryLoadingFalseTopAfterSyncGetsDelayedRead()
    {
        using var db=new Store(Db);
        var early=F(4,6,true,true,true);
        var full=F(0,10,true,true,true);
        var sim=new TimedHistory((ms,_)=>ms<6000?early with {Busy=true}:ms<14000?early:full);
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.True(db.AllKnown(cp.Id,Keys(full.Rows)));
    }

    [Fact]
    public async Task HistoryLoadingSameHeightFlickerCannotCertifyTop()
    {
        using var db=new Store(Db);
        var full=F(0,9,true,true,true);
        var shortView=full with {Rows=Rows(0,7)};
        var sim=new TimedHistory((_,n)=>n<=3 || n%2==0 ? full : shortView);
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(9,cp.Total);
        Assert.InRange(sim.Reads,8,499);
    }

    [Fact]
    public async Task HistoryLoadingCancelBeforeFirstCommitKeepsCutoff()
    {
        using var db=new Store(Db);
        var early=F(0,7,true,true,true);
        using var stop=new CancellationTokenSource();
        var paused=await new Counter(new Fake(early),db,Fast(),p=>{
            if(p.Session.State=="LOADING_HISTORY") stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Equal("CANCELLED",paused.State);
        var saved=db.Read(paused.Id)!;
        Assert.Equal(M(6).Key,saved.StartTip);
        var cp=await new Counter(new Fake(F(0,12,true,true,true)),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(7,cp.Total);
        Assert.False(db.Has(cp.Id,M(7).Key));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HistoryLoadingInterruptedStartupCannotForgetInteriorId(bool late)
    {
        using var db=new Store(Db);
        var full=F(0,10,true,true,true);
        var earlier=full with {Rows=[..Rows(0,4),..Rows(5,5)]};
        var another=full with {Rows=[..Rows(0,6),..Rows(7,3)]};
        using var stop=new CancellationTokenSource();
        int reads=0;
        var start=await new Counter(new Fake(late?earlier:full,another),db,Fast(),p=>{
            if(p.Detail=="Confirming latest position" && ++reads==2) stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Equal("CANCELLED",start.State);
        var summary=Analytics.Compute(db,start,false).Summary;
        Assert.Null(summary.StartTip);
        Assert.Null(summary.StartupPrefix);
        Assert.Null(summary.StartupExtra);
        Assert.Equal(1,summary.Awaiting);
        var absent=late?earlier:another;
        var held=await new Counter(new Fake(absent),db,Fast(),_=>{}).Run(db.Read(start.Id)!,false,default);
        Assert.Equal("STALLED",held.State);
        Assert.Equal(0,held.Total);
        Assert.Equal(1,held.Awaiting);
        var sim=new TimedHistory((ms,_)=>ms<90000?absent:F(0,12,true,true,true));
        var done=await new Counter(sim,db,sim.Control,_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(10,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.True(db.AllKnown(done.Id,Keys(full.Rows)));
        Assert.Empty(sim.Moves);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HistoryLoadingCutoffWaitsDuringColdResume(bool committed)
    {
        using var db=new Store(Db);
        var old=F(0,10,true,true,true);
        var saved=committed?Stopped(db,old.Rows):db.Save(Checkpoint.New(T) with {StartTip=M(9).Key,State="CANCELLED"});
        var partial=F(0,9,true,true,true) with {Rows=[..Rows(0,9),M(10),M(11)]};
        var sim=new TimedHistory((ms,_)=>ms<90000?partial:F(0,12,true,true,true));
        var done=await new Counter(sim,db,sim.Control,_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(10,done.Total);
        Assert.True(db.AllKnown(done.Id,Keys(old.Rows)));
        Assert.Equal(0,done.Duplicates);
        Assert.False(db.Has(done.Id,M(10).Key));
        Assert.Empty(sim.Moves);
    }

    [Theory]
    [InlineData(HistoryBlock.Restore)]
    [InlineData(HistoryBlock.Login)]
    [InlineData(HistoryBlock.Unavailable)]
    public async Task HistoryLoadingManualInterventionHoldsUntilResume(HistoryBlock block)
    {
        using var db=new Store(Db);
        var end=F(4,6,true);
        var full=F(0,12,true,true,true);
        var prompt=full with {Block=block};
        var feed=new Fake(end,end,end,prompt);
        var held=await new Counter(feed,db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",held.State);
        Assert.Equal(6,held.Total);
        Assert.Equal(block,held.History?.Reason);
        Assert.Equal(0,feed.Moves);
        var again=await new Counter(new Fake(prompt),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("STALLED",again.State);
        Assert.Equal(6,again.Total);
        Assert.NotNull(again.Review);
        Assert.Equal(block,db.Read(held.Id)!.History?.Reason);
        var done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(10,done.Total);
        Assert.Equal(0,done.Duplicates);
        Assert.False(db.Has(done.Id,M(10).Key));
    }

    [Theory]
    [InlineData(HistoryBlock.Offline)]
    [InlineData(HistoryBlock.Syncing)]
    public async Task HistoryLoadingTemporaryNoticesFreezeAndRecover(HistoryBlock block)
    {
        using var db=new Store(Db);
        var end=F(5,5,true);
        var full=F(0,11,true,true,true);
        var sim=new TimedHistory((ms,n)=>n<=3?end:ms<90000?full with {Block=block}:full);
        var holds=new List<long>();
        var cp=await new Counter(sim,db,sim.Control,p=>{
            if(p.Session.History?.Reason==block) holds.Add(p.Session.Total);
        }).Run(Checkpoint.New(T),false,default);
        Assert.NotEmpty(holds);
        Assert.All(holds,n=>Assert.Equal(5,n));
        Assert.Empty(sim.Moves);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.Equal(HistoryBlock.None,cp.History!.Reason);
        Assert.InRange(cp.History.WaitMs,88000,94000);
        Assert.False(db.Has(cp.Id,M(10).Key));
    }

    [Fact]
    public async Task HistoryLoadingReconnectToChangedConversationNeverWrites()
    {
        using var db=new Store(Db);
        var end=F(5,5,true);
        var overlay=F(0,12,true,true,true) with {Block=HistoryBlock.Offline};
        var changed=overlay with {Block=HistoryBlock.None,Route="other"};
        var cp=await new Counter(new Fake(end,end,end,overlay,changed),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("WAITING_FOR_CONVERSATION",cp.State);
        Assert.Equal(5,cp.Total);
        Assert.False(db.Has(cp.Id,M(0).Key));
    }

    [Fact]
    public async Task HistoryLoadingLongCallFreezesRetryClockAndArrivals()
    {
        using var db=new Store(Db);
        var end=F(5,5,true);
        var full=F(0,12,true,true,true);
        var sim=new TimedHistory((ms,n)=>n<=3 ? end :
            ms<45000 || ms>=165000 && ms<210000 ? full with {Busy=true} :
            ms<165000 ? full with {CallActive=true} : full);
        int calls=0;
        var cp=await new Counter(sim,db,sim.Control,p=>{
            if(p.Session.History?.Reason!=HistoryBlock.Call) return;
            calls++;
            Assert.Equal(5,p.Session.Total);
        }).Run(Checkpoint.New(T),false,default);
        Assert.InRange(calls,59,61);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.InRange(cp.History!.WaitMs,86000,94000);
        Assert.True(db.AllKnown(cp.Id,Keys(Rows(0,10))));
        Assert.False(db.Has(cp.Id,M(10).Key));
        Assert.Empty(sim.Moves);
    }

    [Fact]
    public async Task HistoryLoadingPauseAtLastCheckRequiresFreshEvidence()
    {
        using var db=new Store(Db);
        var frame=F(0,8,true,true,true);
        var sim=new TimedHistory((_,_)=>frame);
        var control=sim.Control;
        int first=0,checks=0;
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var run=new Counter(sim,db,control,p=>{
            if(p.Detail=="Rechecking the oldest loaded messages." && ++checks==1)
            {
                first=sim.Reads;
                control.Paused=true;
            }
        }).Run(Checkpoint.New(T),false,timeout.Token);
        try
        {
            while(!control.PauseAcknowledged && !run.IsCompleted) await Task.Delay(10,timeout.Token);
            Assert.True(control.PauseAcknowledged);
            Assert.Equal(first,sim.Reads);
        }
        finally { control.Paused=false; }
        var done=await run;
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(8,done.Total);
        Assert.Equal(2,checks);
        Assert.True(sim.Reads-first>=6);
    }

    [Fact]
    public async Task HistoryLoadingSpinnerCannotResetDeadline()
    {
        using var db=new Store(Db);
        var full=F(0,8,true,true,true);
        var sim=new TimedHistory((_,n)=>full with {Block=n%3==0 ? HistoryBlock.Syncing : HistoryBlock.None,
            Busy=n%3!=0,Height=100+n});
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.InRange(sim.Ms,105000,108000);
        Assert.Equal(0,cp.Total);
        Assert.Empty(sim.Moves);
        Assert.True(cp.History!.Retries>20);
    }

    [Fact]
    public async Task HistoryLoadingSilentTopEventuallyConfirmsSameIds()
    {
        using var db=new Store(Db);
        var full=F(0,8,true,true,true);
        var sim=new TimedHistory((ms,_)=>full with {Evidence=ms>=115000});
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(8,cp.Total);
        Assert.Equal(0,cp.Duplicates);
        Assert.InRange(sim.Moves.Count,0,6);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("original")]
    [InlineData("unkeyed")]
    public async Task HistoryLoadingNinetySecondSilentOmission(string mode)
    {
        using var db=new Store(Db);
        var full=F(0,10,true,true,true);
        var early=full with {Rows=[..Rows(0,4),..Rows(5,5)]};
        var saved=mode=="original"?Stopped(db,full.Rows):Checkpoint.New(T);
        var sim=new TimedHistory((ms,n)=>{
            if(ms>=90000 || mode=="pending" && n==4) return full;
            if(mode=="unkeyed") return full with {Rows=[..Rows(0,4),M(4) with {Id=null},..Rows(5,5)]};
            return early;
        });
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.Equal(0,cp.Duplicates);
        Assert.True(db.AllKnown(cp.Id,Keys(full.Rows)));
        Assert.Equal(mode=="pending"?1:0,cp.Recovered);
        Assert.Empty(sim.Moves);
    }

    [Fact]
    public async Task HistoryLoadingSlowOverlapShrinksStepAndExtendsWaitBudget()
    {
        using var db=new Store(Db);
        var first=F(12,8,true);
        var second=F(8,8);
        var last=F(0,11,false,true,true);
        var sim=new TimedHistory((ms,n)=>n<=4?first:ms<50000 ? second with {Busy=true} :
            ms<54000?second : ms<180000?last with {Busy=true}:last);
        var cp=await new Counter(sim,db,sim.Control,_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(20,cp.Total);
        Assert.Contains(sim.Moves,m=>m.Action=="older");
        Assert.Contains(sim.Moves,m=>m.Action=="careful" && m.At>=50000);
        Assert.DoesNotContain(sim.Moves,m=>m.At>54000 && m.At<180000);
        Assert.True(cp.History!.SlowestLoadMs>=120000);
        Assert.Equal(0,cp.Duplicates);
    }

    [Fact]
    public async Task HistoryLoadingMissingIdInReviewSurvivesTwoInterruptions()
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,8));
        var whole=F(0,8,true,true,true);
        var delayed=whole with {Gaps=[new("id3","id10","id4")], Busy=true};
        using var cancel=new CancellationTokenSource();
        var held=await new Counter(new Fake(delayed),db,Fast(),p=>{
            if(p.Session.Rendering!=null) cancel.Cancel();
        }).Run(start,false,cancel.Token);
        Assert.Equal("CANCELLED",held.State);
        Assert.NotNull(db.Read(start.Id)!.Rendering);
        var still=await new Counter(new Fake(whole),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("STALLED",still.State);
        Assert.Equal(8,still.Total);
        var confirmed=whole with {Rows=[..Rows(0,4),M(10),..Rows(4,4)]};
        var done=await new Counter(new Fake(confirmed),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(9,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.Equal(1,done.Recovered);
    }

    sealed class GuardedFeed(Frame frame,int refuse) : IConversationAdapter,IHistoryGuard
    {
        int checks;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)=>Task.FromResult(frame);
        public Task MoveAsync(string thread,string action,CancellationToken ct)=>throw new InvalidOperationException();
        public Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)=>
            Task.FromResult(++checks==refuse?HistoryBlock.Restore:HistoryBlock.None);
    }

    [Theory]
    [InlineData("first")]
    [InlineData("finish")]
    [InlineData("update")]
    [InlineData("repair")]
    public async Task HistoryLoadingPromptAfterObservationPreventsCommit(string mode)
    {
        using var db=new Store(Db);
        var frame=F(0,10,true,true,true);
        var start=mode switch {
            "repair"=>Stopped(db,frame.Rows.Where(x=>x.Id!="id4").ToArray()),
            "update"=>db.Commit(Checkpoint.New(T) with {State="COMPLETED"},Rows(0,8),Keys(Rows(0,4)),latest:Keys(Rows(4,4))),
            _=>Checkpoint.New(T)
        };
        var cp=await new Counter(new GuardedFeed(frame,mode=="finish"?2:1),db,Fast(),_=>{}).Run(start,false,default,mode=="update");
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(HistoryBlock.Restore,cp.History!.Reason);
        var kept=db.Read(cp.Id)!;
        Assert.Equal(mode=="finish"?10:start.Total,kept.Total);
        if(mode=="update") Assert.Equal(start.Revision,kept.Revision);
        if(mode=="repair") Assert.False(db.Has(cp.Id,M(4).Key));
    }
}
