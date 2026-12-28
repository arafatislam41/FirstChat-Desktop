using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    [Theory]
    [InlineData("startup")]
    [InlineData("resume")]
    [InlineData("hidden")]
    [InlineData("review")]
    public async Task Review08AnonymousSlotNextToLoadingArrival(string mode)
    {
        using var db=new Store(Db);
        var saved=mode=="startup"?Checkpoint.New(T) with {StartTip=M(3).Key}:
            Stopped(db,Rows(0,4),2) with {State=mode=="review"?"STALLED":"CANCELLED"};
        RenderGap[] gaps=[new("id3",null,"id4"),new("id3","id4","id5")];
        var partial=F(0,0,true,true,true) with {Busy=true,GapOnly=true,
            Rows=mode=="hidden"?[M(0),M(1),M(2),M(5)]:[M(0),M(1),M(2),M(3),M(5)],
            Gaps=mode=="hidden"?[..gaps,new("id2","id3","id4")]:gaps};
        var done=await new Counter(new Fake(partial,F(0,6,true,true,true)),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(4,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.False(db.AnyKnown(done.Id,Keys(Rows(4,2))));
    }

    [Theory]
    [InlineData("startup",false)]
    [InlineData("resume",true)]
    [InlineData("resume",false)]
    [InlineData("initial-gap",true)]
    [InlineData("review",true)]
    [InlineData("interior",true)]
    [InlineData("missing",true)]
    public async Task Review08AbsentCutoffPreservesUncertainTuple(string mode,bool interrupt)
    {
        using var db=new Store(Db);
        var saved=mode switch {
            "startup"=>Checkpoint.New(T) with {StartTip=M(3).Key,StartupPrefix=Keys(Rows(0,4))},
            "initial-gap"=>Checkpoint.New(T) with {StartTip=M(3).Key,Rendering=[new RenderGap("id0","id1","id2").AsKeys()]},
            "review"=>Stopped(db,Rows(0,4),2),
            _=>Stopped(db,Rows(0,4),2) with {State="CANCELLED"}
        };
        var partial=F(0,0,true) with {Rows=[M(0),M(1),M(2),M(4),M(6)],Busy=true,Gaps=[new("id4","id5","id6")]};
        if(mode=="review")
        {
            var bottom=F(1,3,true);
            partial=partial with {Bottom=false,Rows=[M(1),M(2),M(6)],Gaps=[new("id2","id5","id6")]};
            saved=await Interrupt07(db,saved,bottom,bottom,partial);
            Assert.Empty(saved.Review!);
        }
        else if(interrupt) saved=await Interrupt07(db,saved,partial);
        if(interrupt) Assert.Contains(saved.Rendering!,g=>g.Unplaced && g.Id==M(5).Key && g.Right==M(6).Key);
        var full=mode switch {
            "interior"=>F(0,0,true,true,true) with {Rows=[M(0),M(1),M(2),M(4),M(5),M(6),M(3)]},
            "missing"=>F(0,4,true,true,true),
            _=>F(0,7,true,true,true)
        };
        var done=await new Counter(interrupt?new Fake(full):new Fake(partial,full),db,Fast(),_=>{}).Run(saved,false,default);
        if(mode=="interior" && done.State=="STALLED")
            done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(db.Read(done.Id)!,false,default);
        Assert.Equal(mode=="missing"?"STALLED":"COMPLETED",done.State);
        Assert.Equal(mode=="interior"?7:4,done.Total);
        Assert.Equal(mode=="interior",db.Has(done.Id,M(5).Key));
        if(mode=="missing") Assert.NotNull(db.Read(done.Id)!.Rendering);
        else Assert.Equal(0,done.Awaiting);
    }

    [Theory]
    [InlineData("single")]
    [InlineData("vanish")]
    [InlineData("guard")]
    [InlineData("narrow")]
    [InlineData("inside-right")]
    public async Task Review08RequireCurrentProofForArrivalWaiver(string mode)
    {
        using var db=new Store(Db);
        var gap=new RenderGap("id4","id5",mode=="inside-right"?"id2":"id6").AsKeys() with {Unplaced=true};
        var saved=Stopped(db,Rows(0,4),2) with {Rendering=[gap],Review=[]};
        int reads=0;
        var feed=new ChangingViews((step,checks)=>{
            if(mode=="narrow") return step switch {0=>F(4,4,true),1=>F(1,4),_=>F(0,3,false,true,true)};
            bool shown=mode switch {"single"=>++reads==1,"vanish"=>++reads<=2,"guard"=>checks==0,_=>true};
            return shown?F(0,0,true,true,true) with {Rows=[M(0),M(1),M(2),M(3),M(4),M(6)]}:F(0,4,true,true,true);
        },(_,checks)=>mode=="guard" && checks==0?HistoryBlock.Recheck:HistoryBlock.None);
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(mode=="narrow"?"COMPLETED":"STALLED",done.State);
        Assert.Equal(4,done.Total);
        if(mode!="narrow") Assert.Equal(gap,Assert.Single(db.Read(done.Id)!.Rendering!));
        else Assert.Equal(0,done.Awaiting);
    }

    [Theory]
    [InlineData("correct")]
    [InlineData("missing")]
    [InlineData("swapped")]
    public async Task Review08HandoffAcrossThreeRowPrepend(string mode)
    {
        using var db=new Store(Db);
        var gap=new RenderGap("id0","id1","id3").AsKeys() with {Unplaced=true};
        var saved=Stopped(db,Rows(2,4),2) with {Rendering=[gap],Review=[]};
        var feed=new ChangingViews((step,_)=>step switch {
            0=>F(3,3,true),1=>F(2,3),
            _=>F(0,0,false,true,true) with {Rows=mode=="missing"?[M(0),M(2)]:mode=="swapped"?[M(1),M(0),M(2)]:Rows(0,3)}
        });
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(mode=="correct"?"COMPLETED":"STALLED",done.State);
        Assert.Equal(mode=="correct"?6:4,done.Total);
        if(mode!="correct") Assert.Equal(gap,Assert.Single(db.Read(done.Id)!.Rendering!));
        else Assert.True(db.AllKnown(done.Id,Keys(Rows(0,6))));
    }

    [Theory]
    [InlineData("remove")]
    [InlineData("pause")]
    [InlineData("voice")]
    [InlineData("album")]
    [InlineData("never")]
    public async Task Review08ClippedCandidateChangesBeforeConfirm(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4),2);
        var control=Fast();
        int reads=0;
        var preview=mode=="album"?M(8) with {Kind="photo",PhotoCount=1}:M(8);
        var rich=mode=="album"?M(8) with {Kind="photo",PhotoCount=3}:M(8) with {Kind="voice"};
        var feed=new ChangingViews((step,_)=>{
            if(step==0) return F(0,0,true) with {Rows=[M(9),M(2),M(3)]};
            if(step==1) return F(0,0) with {Rows=[preview,M(9),M(2)]};
            reads++;
            if(reads>=3 && mode is "remove" or "pause") return F(0,2,false,true,true);
            var row=reads==3 || reads>=5 && mode!="never"?rich:preview;
            return F(0,0,false,true,true) with {Rows=[M(0),M(1),row]};
        });
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(8));
        var run=new Counter(feed,db,control,p=>{
            if(mode=="pause" && reads==2 && p.Session.State=="RECOVERING") control.Paused=true;
        }).Run(saved,false,timeout.Token);
        if(mode=="pause")
        {
            try
            {
                while(!control.PauseAcknowledged && !run.IsCompleted) await Task.Delay(5,timeout.Token);
                Assert.True(control.PauseAcknowledged);
            }
            finally { control.Paused=false; }
        }
        var done=await run;
        bool valid=mode is "voice" or "album";
        Assert.Equal(valid?"COMPLETED":"STALLED",done.State);
        Assert.Equal(valid?6:4,done.Total);
        Assert.Equal(mode=="voice"?1:0,done.Voices);
        Assert.Equal(mode=="album"?3:0,done.Photos);
        Assert.Equal(valid,db.Has(done.Id,M(8).Key));
        if(!valid) Assert.False(db.Has(done.Id,M(9).Key));
    }

    [Fact]
    public async Task Review08LegacyDisconnectedRenderingShowsRecount()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4),2) with {State="CANCELLED",Rendering=[new RenderGap("id7","id8","id9").AsKeys()]};
        var feed=new ChangingViews((step,_)=>step switch {0=>F(6,5,true),1=>F(2,4),_=>F(0,4,false,true,true)});
        string detail="";
        var done=await new Counter(feed,db,Fast(),p=>detail=p.Detail).Run(saved,false,default);
        var held=db.Read(done.Id)!;
        Assert.Equal("STALLED",done.State);
        Assert.Equal(4,held.Total);
        Assert.Equal(saved.Rendering,held.Rendering);
        Assert.Equal(saved.OrderWindows,held.OrderWindows);
        Assert.Contains("recount separately",detail);
    }
}
