using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    static async Task<Checkpoint> Interrupt07(Store db, Checkpoint saved, params Frame[] frames)
    {
        using var stop=new CancellationTokenSource();
        var held=await new Counter(new Fake(frames),db,Fast(),p=>{
            if(p.Session.History?.Retries>0) stop.Cancel();
        }).Run(saved,false,stop.Token);
        Assert.Equal("CANCELLED",held.State);
        return db.Read(held.Id)!;
    }

    [Theory]
    [InlineData("startup")]
    [InlineData("resume")]
    [InlineData("reverse")]
    [InlineData("review")]
    public async Task Review07AdjacentArrivalsDoNotExtendFrozenTip(string mode)
    {
        using var db=new Store(Db);
        var start=mode=="startup"?Checkpoint.New(T) with {StartTip=M(3).Key}:
            Stopped(db,Rows(0,4),2) with {State=mode=="review"?"STALLED":"CANCELLED"};
        RenderGap[] slots=[new("id3","id4","id5"),new("id4","id5",null)];
        var pending=F(0,4,true,true,true) with {
            Busy=true,GapOnly=true,Gaps=mode=="reverse"?slots.Reverse().ToArray():slots
        };
        var done=await new Counter(new Fake(pending,F(0,6,true,true,true)),db,Fast(),_=>{}).Run(start,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(4,done.Total);
        Assert.Null(done.Rendering);
        Assert.False(db.AnyKnown(done.Id,Keys(Rows(4,2))));
        Assert.Equal(0,done.History!.Retries);
    }

    [Fact]
    public async Task Review07MixedSlotsKeepInteriorObligation()
    {
        using var db=new Store(Db);
        var start=Checkpoint.New(T) with {StartTip=M(3).Key};
        var pending=F(0,4,true,true,true) with {Rows=[M(0),M(2),M(3)], Busy=true,GapOnly=true,
            Gaps=[new("id4","id5",null),new("id0","id1","id2"),new("id3","id4","id5")]};
        var held=await Interrupt07(db,start,pending);
        Assert.Equal(M(1).Key,Assert.Single(held.Rendering!).Id);
        var done=await new Counter(new Fake(F(0,6,true,true,true)),db,Fast(),_=>{}).Run(held,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(4,done.Total);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Review07StartupWithNoLeftNeighbour(bool restore)
    {
        using var db=new Store(Db);
        var first=F(1,3,true) with {Busy=true,Gaps=[new(null,"id0","id1")]};
        var held=await Interrupt07(db,Checkpoint.New(T),first);
        Assert.Equal(M(3).Key,held.StartTip);
        var feed=new ChangingViews((step,_)=>{
            int offset=Math.Max(restore?0:1,4-step);
            return F(offset,4,step==0,step>=4,step>=4);
        });
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(held,false,default);
        Assert.Equal(restore?"COMPLETED":"STALLED",done.State);
        Assert.Equal(restore?4:0,done.Total);
        Assert.Equal(restore,db.Has(done.Id,M(0).Key));
        Assert.False(db.Has(done.Id,M(4).Key));
        if(!restore)Assert.NotNull(db.Read(done.Id)!.Rendering);
    }

    [Theory]
    [InlineData("chain")]
    [InlineData("reverse")]
    [InlineData("unsaved")]
    [InlineData("left")]
    [InlineData("left-chain")]
    public async Task Review07ClippedObligationsSurviveRestore(string kind)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4),2);
        var bottom=F(2,2,true);
        RenderGap[] pair=[new("id1","id7","id8"),new("id7","id8",null)];
        var partial=kind switch {
            "unsaved"=>F(0,2,false,true) with {Rows=[M(0),M(1),M(7)],Busy=true,Gaps=[new("id7","id8",null)]},
            "left"=>bottom with {Busy=true,Gaps=[new(null,"id7","id2")]},
            "left-chain"=>bottom with {Busy=true,Gaps=[new("id7","id8","id2"),new(null,"id7","id8")]},
            _=>F(0,2,false,true) with {Busy=true,Gaps=kind=="chain"?pair:pair.Reverse().ToArray()}
        };
        var held=kind is "left" or "left-chain"?await Interrupt07(db,start,partial):await Interrupt07(db,start,bottom,bottom,partial);
        string file=Path.Combine(folder,"pending.fchistory");
        Assert.Equal(1,db.BackupHistory(file));
        using var copy=new Store(Path.Combine(folder,"restore.db"));
        Assert.Equal(1,copy.RestoreHistory(file));
        var saved=copy.Read(held.Id)!;
        var missing=F(0,4,true,true,true);
        var wrong=await new Counter(new Fake(missing),copy,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",wrong.State);
        Assert.Equal(4,wrong.Total);
        Assert.NotNull(saved.Rendering);
        if(kind!="left")
        {
            var swapped=missing with {Rows=[M(0),M(1),M(8),M(7),M(2),M(3)]};
            wrong=await new Counter(new Fake(swapped),copy,Fast(),_=>{}).Run(copy.Read(held.Id)!,false,default);
            Assert.Equal("STALLED",wrong.State);
            Assert.Equal(4,wrong.Total);
            Assert.NotNull(copy.Read(held.Id)!.Rendering);
        }
        var full=missing with {Rows=kind=="left"?[M(0),M(1),M(7),M(2),M(3)]:[M(0),M(1),M(7),M(8),M(2),M(3)]};
        var done=await new Counter(new Fake(full),copy,Fast(),_=>{}).Run(copy.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(full.Rows.Length,done.Total);
        Assert.True(copy.AllKnown(done.Id,Keys(full.Rows)));
        Assert.Equal(0,done.Awaiting+done.Duplicates);
    }

    [Theory]
    [InlineData("hidden")]
    [InlineData("no-slot")]
    [InlineData("older-chain")]
    [InlineData("older-reverse")]
    [InlineData("older-hidden")]
    [InlineData("right-clip")]
    public async Task Review07ChainsBeyondEndpointsStayOutsideReview(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(3,4),2);
        var bottom=F(4,3,true);
        RenderGap[] pair=[new("id0","id1","id2"),new("id1","id2","id4")];
        var partial=mode switch {
            "hidden"=>F(0,0) with {Rows=[M(4),M(5),M(8),M(10)],Gaps=[new("id5","id6","id7"),new("id6","id7","id8"),new("id8","id9","id10")]},
            "no-slot"=>F(0,0) with {Rows=[M(4),M(5),M(7),M(9)],Gaps=[new("id7","id8","id9")]},
            "right-clip"=>F(0,0) with {Rows=[M(4),M(5),M(7)],Gaps=[new("id7","id8",null)]},
            "older-hidden"=>F(0,0) with {Rows=[M(-1),M(1),M(4),M(5)],Gaps=[new("id-1","id0","id1"),new("id1","id2","id3"),new("id2","id3","id4")]},
            _=>F(0,0) with {Rows=[M(0),M(4),M(5)],Gaps=mode=="older-chain"?pair:pair.Reverse().ToArray()}
        };
        var held=await Interrupt07(db,saved,bottom,bottom,partial with {Busy=true});
        Assert.Empty(held.Review!);
        var full=mode=="older-hidden"?F(-1,12,true,true,true):F(0,11,true,true,true);
        var done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(held,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(mode=="older-hidden"?8:7,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.False(db.AnyKnown(done.Id,Keys(Rows(7,4))));
    }

    [Theory]
    [InlineData("return")]
    [InlineData("absent")]
    [InlineData("missing")]
    [InlineData("left")]
    public async Task Review07SmallViewportMustProvePrepend(string mode)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(2,4),2);
        var bottom=F(3,3,true);
        var gap=mode=="left"?bottom with {Busy=true,Gaps=[new(null,"id1","id3")]}:
            F(0,0) with {Rows=[M(0),M(3),M(4)],Busy=true,Gaps=[new("id0","id1","id3")]};
        var held=await Interrupt07(db,saved,bottom,bottom,gap);
        Assert.NotNull(held.Rendering);
        var feed=new ChangingViews((step,_)=>step==0 || mode=="absent"?F(2,4,true):
            mode=="missing"?F(0,0,false,true,true) with {Rows=[M(0),M(2),M(3)]}:F(0,4,false,true,true));
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(held,false,default);
        bool complete=mode is "return" or "left";
        Assert.Equal(complete?"COMPLETED":"STALLED",done.State);
        Assert.Equal(complete?6:4,done.Total);
        Assert.InRange(feed.Moves.Count,1,12);
        Assert.Equal("careful",feed.Moves[0]);
        if(complete)Assert.True(db.AllKnown(done.Id,Keys(Rows(0,6))));
        else Assert.NotNull(db.Read(done.Id)!.Rendering);
    }

    [Theory]
    [InlineData("voice")]
    [InlineData("photo")]
    public async Task Review07PromotedClippedCandidateNeedsAnotherRead(string kind)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4),2);
        int reads=0;
        var preview=kind=="photo"?M(8) with {Kind="photo",PhotoCount=1}:M(8);
        var hydrated=M(8) with {Kind=kind,PhotoCount=kind=="photo"?2:0};
        var feed=new ChangingViews((step,_)=>step switch {
            0=>F(0,0,true) with {Rows=[M(9),M(2),M(3)]},
            1=>F(0,0) with {Rows=[preview,M(9),M(2)]},
            _=>F(0,0,false,true,true) with {Rows=[M(0),M(1),++reads<3?preview:hydrated]}
        });
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(6,done.Total);
        Assert.Equal(kind=="photo"?2:0,done.Photos);
        Assert.Equal(kind=="voice"?1:0,done.Voices);
        Assert.Equal(0,done.Duplicates);
    }

    [Fact]
    public async Task Review07EmptyUpdateRetainsAllTipAnchors()
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4)) with {State="COMPLETED"};
        var feed=new ChangingViews((step,_)=>step==0?F(3,1,true):F(1,3));
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(start,false,default,true);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(start.Latest,db.Read(done.Id)!.Latest);
        Assert.Equal(4,done.Total);
    }

    [Theory]
    [InlineData("review")]
    [InlineData("rendering")]
    public async Task Review07LegacyOutsideObligationsStayIntact(string mode)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4),2);
        var stored=db.Save(start with {
            Review=mode=="review"?[M(4).Key]:null,State="CANCELLED",
            Rendering=[new RenderGap("id4","id5","id6").AsKeys()]
        });
        var full=F(0,7,true,true,true);
        string detail="";
        var done=await new Counter(new Fake(full),db,Fast(),p=>detail=p.Detail).Run(stored,false,default);
        var held=db.Read(start.Id)!;
        Assert.Equal("STALLED",done.State);
        Assert.Equal(4,held.Total);
        Assert.Equal(stored.Review,held.Review);
        Assert.Equal(stored.Rendering,held.Rendering);
        Assert.Equal(stored.OrderWindows,held.OrderWindows);
        if(mode=="rendering") Assert.Contains("recount separately",detail);
        Assert.False(db.AnyKnown(start.Id,Keys(Rows(4,3))));
    }

    [Theory]
    [InlineData("wrong-side")]
    [InlineData("cyclic")]
    [InlineData("known")]
    public async Task Review07DamagedArrivalChainCannotEraseSavedEvidence(string mode)
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,4),2) with {State="CANCELLED"};
        var gap=mode switch {
            "wrong-side"=>new RenderGap("id4","id5","id1"),
            "cyclic"=>new RenderGap("id4","id5","id4"),
            _=>new RenderGap("id4","id1",null)
        };
        var pending=F(0,4,true,true,true) with {Busy=true,GapOnly=true,
            Gaps=[new("id3","id4",gap.Id),gap]};
        var held=await new Counter(new Fake(pending),db,Fast(),_=>{}).Run(start,false,default);
        Assert.Equal("STALLED",held.State);
        Assert.Equal(4,held.Total);
        Assert.False(db.Has(start.Id,M(4).Key));
    }

    [Fact]
    public async Task Review07GrowthOfAlbumOnMiddleUpdateView()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4)) with {State="COMPLETED"};
        var feed=new ChangingViews((step,_)=>{
            var f=step switch {0=>F(10,5,true),1=>F(6,6),_=>F(1,7)};
            if(step<2) f.Rows[step==0?0:4]=M(10) with {Kind="photo",PhotoCount=step+1};
            return f;
        });
        var done=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default,true);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(15,done.Total);
        Assert.Equal(1,done.PhotoMessages);
        Assert.Equal(2,done.Photos);
        Assert.Equal(0,done.Duplicates);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Review07ResumeWithHiddenCutoffAndTwoArrivalGaps(bool cancel)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,4),2) with {State="CANCELLED"};
        var partial=F(0,0,true) with {Rows=[M(0),M(1),M(2),M(5),M(7)],Busy=true,GapOnly=true,
            Gaps=[new("id5","id6","id7"),new("id3","id4","id5"),new("id2","id3","id4")]};
        var full=F(0,8,true,true,true);
        if(cancel)
        {
            saved=await Interrupt07(db,saved,partial);
            Assert.Equal(M(3).Key,Assert.Single(saved.Rendering!).Id);
            full=F(0,4,true,true,true);
        }
        var done=await new Counter(cancel?new Fake(full):new Fake(partial,full),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(4,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.False(db.AnyKnown(done.Id,Keys(Rows(4,4))));
    }
}
