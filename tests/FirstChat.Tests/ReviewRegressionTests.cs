using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    static string[] Keys(IEnumerable<Item> rows) => rows.Select(r=>r.Key).ToArray();
    static Checkpoint Stopped(Store db, Item[] rows, int window=3) =>
        db.Commit(Checkpoint.New(T) with {State="STALLED"},rows,Keys(rows.Take(window)),latest:Keys(rows.TakeLast(window)));

    [Fact]
    public async Task RecycledCutoffDoesNotRetainArrivals()
    {
        using var db=new Store(Db);
        var old=Stopped(db,Rows(0,6));
        var full=F(0,7,true,true,true);
        var hidden=full with {Rows=[..Rows(0,5),M(6)]};
        var result=await new Counter(new Fake(full,hidden,full),db,Fast(),_=>{}).Run(old,false,default);
        Assert.Equal("COMPLETED",result.State);
        Assert.Equal(6,result.Total);
        Assert.False(db.Has(old.Id,M(6).Key));
    }

    [Fact]
    public async Task LegacyTipCanContainAPreviouslyRecoveredRecord()
    {
        using var db=new Store(Db);
        var old=db.Commit(Checkpoint.New(T) with {State="STALLED"},Rows(0,10),Keys(Rows(0,4)),latest:Keys([M(5),M(6),M(8),M(9)]));
        var result=await new Counter(new Fake(F(0,10,true,true,true)),db,Fast(),_=>{}).Run(old,false,default);
        Assert.Equal("COMPLETED",result.State);
        Assert.Equal(Keys(Rows(5,5)),result.Latest);
        Assert.Equal(10,result.Total);
    }

    [Theory]
    [InlineData("flicker")]
    [InlineData("adjacent")]
    [InlineData("recycled")]
    public async Task InteriorEvidenceDistinguishesRecyclingFromDisappearance(string kind)
    {
        using var db=new Store(Db);
        var old=Stopped(db,Rows(0,6));
        var full=F(0,6,true,true,true);
        var one=full with {Rows=[..Rows(0,3),M(7),..Rows(3,3)]};
        var two=full with {Rows=[..Rows(0,3),M(7),M(8),..Rows(3,3)]};
        var skip=full with {Rows=[..Rows(0,3),M(4),M(5)]};
        var feed=kind switch
        {
            "flicker"=>new Fake(one,one,full,one),
            "adjacent"=>new Fake(one,two),
            _=>new Fake(one,one,skip,one)
        };
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(old,false,default);
        Assert.Equal(kind=="flicker"?"STALLED":"COMPLETED",cp.State);
        Assert.Equal(kind=="flicker"?6:kind=="adjacent"?8:7,cp.Total);
        Assert.Equal(0,cp.Duplicates);
    }

    [Fact]
    public async Task SkipOverNewestCannotHideAnInteriorRecord()
    {
        using var db=new Store(Db);
        var old=db.Commit(Checkpoint.New(T) with {State="CANCELLED"},Rows(10,11),Keys(Rows(10,3)),latest:Keys(Rows(17,4)));
        var frame=F(0,17,true,true,true) with {Rows=[..Rows(0,14),M(45),..Rows(14,3)]};
        var cp=await new Counter(new Fake(frame),db,Fast(),_=>{}).Run(old,false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(11,cp.Total);
        Assert.Contains(M(45).Key,cp.Review!);
    }

    [Fact]
    public async Task LateInsertionCanHydrateWithoutInvalidatingProof()
    {
        using var db=new Store(Db);
        var full=F(0,10,true,true,true);
        var original=full with {Rows=[..Rows(0,4),..Rows(5,5)]};
        var later=full with {Rows=full.Rows.Select(x=>x.Id=="id4"?x with {Kind="voice"}:x).ToArray()};
        var cp=await new Counter(new Fake(original,original,original,full,later),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.Equal(1,cp.Voices);
    }
    [Fact]
    public async Task RepeatedIdCannotMoveAcrossAnotherMessage()
    {
        using var db=new Store(Db);
        var frame=F(0,5,true,true,true) with {Rows=[M(0),M(4),..Rows(1,4)]};
        var cp=await new Counter(new Fake(frame),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(0,cp.Total);
    }
    [Fact]
    public async Task DeletedUpdateBoundaryStopsAtFirstKnownBatch()
    {
        using var db=new Store(Db);
        var saved=db.Commit(Checkpoint.New(T) with {State="COMPLETED"},Rows(0,100),Keys(Rows(0,6)),latest:Keys(Rows(94,6)));
        var initial=F(92,8,true) with {Rows=[..Rows(92,7),M(100)]};
        var feed=new Fake(initial,initial,initial,F(88,8),F(84,8));
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default,true);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(0,feed.Moves);
        Assert.Equal(saved.Total,db.Read(saved.Id)!.Total);
        Assert.Equal("COMPLETED",db.Read(saved.Id)!.State);
    }
    [Fact]
    public void SenderIdentityIsRequiredForCorrections()
    {
        using var db=new Store(Db);
        var cp=Stopped(db,Rows(0,6));
        Assert.Null(db.ConfirmBatch(cp,[M(1) with {Kind="voice",Sender="Different"}]));
        Assert.Equal(0,db.Read(cp.Id)!.Voices);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DuplicateRepresentationsKeepMetadata(bool reversed)
    {
        var text=M(1);
        var album=text with {Kind="photo",PhotoCount=2,Text=null,Time=null};
        var merged=MessageIdentityEngine.Merge(reversed?[album,text]:[text,album]);
        Assert.Equal("photo",merged.Kind);
        Assert.Equal(2,merged.PhotoCount);
        Assert.Equal(text.Text,merged.Text);
        Assert.Equal(text.Time,merged.Time);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SavedMediaCorrectionsAreAtomic(bool conflict)
    {
        using var db=new Store(Db);
        var rows=Rows(0,10);
        rows[4]=M(4) with {Kind="photo",PhotoCount=1};
        rows[5]=M(5) with {Kind="voice"};
        var saved=Stopped(db,rows);
        var updated=rows.ToArray();
        updated[3]=M(3) with {Kind="voice"};
        updated[4]=M(4) with {Kind="photo",PhotoCount=3};
        if(conflict) updated[5]=M(5) with {Kind="photo",PhotoCount=2};
        var frame=F(0,10,true,true,true) with {Rows=[..updated[..7],M(11),..updated[7..]]};
        var cp=await new Counter(new Fake(frame),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(conflict?"STALLED":"COMPLETED",cp.State);
        Assert.Equal(conflict?1:2,cp.Voices);
        Assert.Equal(conflict?1:3,cp.Photos);
        Assert.Equal(conflict?0:2,cp.Corrections);
        Assert.Equal(conflict?10:11,cp.Total);
        Assert.True(db.MatchesTotals(cp));
        Assert.Equal(!conflict,db.Has(saved.Id,M(11).Key));
    }

    [Fact]
    public async Task OrderBetweenAnchorsSurvivesBackup()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,31));
        var copy=Path.Combine(folder,"order.fchistory");
        db.BackupHistory(copy);
        using var restored=new Store(Path.Combine(folder,"copy.db"));
        Assert.Equal(1,restored.RestoreHistory(copy));
        var frame=F(0,31,true,true,true);
        (frame.Rows[14],frame.Rows[15])=(frame.Rows[15],frame.Rows[14]);
        var cp=await new Counter(new Fake(frame),restored,Fast(),_=>{}).Run(restored.Read(saved.Id)!,false,default);
        Assert.Equal(ReviewStop.Order,cp.LastReview?.Reason);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(31,cp.Total);
    }

    [Fact]
    public async Task UnknownSenderAndCallHaveSeparateTotals()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,6));
        var unknown=M(7) with {Sender=null};
        var call=M(9) with {Sender=null,Kind="missed-call"};
        var frame=F(0,6,true,true,true) with {Rows=[..Rows(0,3),unknown,call,..Rows(3,3)]};
        var cp=await new Counter(new Fake(frame),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal((7L,1L,1L,1L),(cp.Total,cp.Unknown,cp.Calls,cp.Recovered));
        Assert.True(cp.Balanced);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    public async Task AnonymousGapRequiresAllInterveningRecords(int count)
    {
        using var db=new Store(Db);
        var loading=F(0,8,true,true,true) with { Gaps=[new("id3",null,"id4")],Busy=true };
        var whole=loading with {Rows=[..Rows(0,4),..Rows(20,count),..Rows(4,4)],Gaps=null,Busy=false};
        var cp=await new Counter(new Fake(loading,whole),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal(count==0?"STALLED":"COMPLETED",cp.State);
        Assert.Equal(count==0?0:8+count,cp.Total);
        Assert.Equal(count==0?1:0,cp.Awaiting);
    }

    [Fact]
    public void PromotionHasNoCycles()
    {
        Assert.True(MessageIdentityEngine.Promotion("reply","voice"));
        Assert.True(MessageIdentityEngine.Promotion("forwarded","photo"));
        Assert.True(MessageIdentityEngine.Promotion("video","reel"));
        var remaining=Item.Kinds.ToHashSet();
        while(remaining.Count>0)
        {
            var roots=remaining.Where(k=>!remaining.Any(other=>MessageIdentityEngine.Promotion(other,k))).ToArray();
            Assert.NotEmpty(roots);
            remaining.ExceptWith(roots);
        }
    }

    [Theory]
    [InlineData("voice")]
    [InlineData("sender")]
    [InlineData("missing")]
    public async Task ReopenPendingInsertionOnSmallerViewport(string scenario)
    {
        using var db=new Store(Db);
        var full=F(0,12,true,true,true);
        var early=full with {Rows=full.Rows.Where((_,i)=>i!=5).ToArray()};
        using var stop=new CancellationTokenSource();
        var closed=await new Counter(new Fake(early,early,early,full),db,Fast(),p=>{
            if(p.Session.PendingCount>0)stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Equal(1,closed.PendingCount);
        var middle=F(3,6);
        middle.Rows[2]=M(5) with {Kind="voice",Sender=scenario=="sender"?"Other":"Example"};
        if(scenario=="missing") middle=middle with {Rows=middle.Rows.Where(x=>x.Id!="id5").ToArray()};
        var end=F(7,5,true);
        var edge=F(0,5,false,true,true);
        var cp=await new Counter(new Fake(end,end,end,middle,middle,edge),db,Fast(),_=>{}).Run(db.Read(closed.Id)!,false,default);
        Assert.Equal(scenario=="voice"?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(scenario=="voice"?12:11,cp.Total);
        Assert.Equal(scenario=="voice"?1:0,cp.Voices);
        Assert.Equal(scenario=="voice"?0:1,cp.PendingCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StartupPrefixMustReturnBeforeCompletion(bool returns)
    {
        using var db=new Store(Db);
        var end=F(10,10,true);
        var pushed=F(14,10,true);
        var edge=F(0,17,false,true,true);
        if(!returns) edge=edge with {Rows=edge.Rows.Where(x=>x.Id!="id12").ToArray()};
        var cp=await new Counter(new Fake(end,pushed,pushed,pushed,edge),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal(returns?"COMPLETED":"STALLED",cp.State);
        if(returns) Assert.Equal(20,cp.Total);
        Assert.False(db.Has(cp.Id,M(20).Key));
    }

    [Fact]
    public async Task UnbracketedOvershootDoesNotBecomePermanent()
    {
        using var db=new Store(Db);
        var old=Stopped(db,Rows(10,11)) with {State="CANCELLED"};
        var end=F(15,6,true);
        var jump=F(8,6) with {Rows=[M(8),M(9),M(11),M(12),M(21)]};
        var paused=await new Counter(new Fake(end,end,end,jump),db,Fast(),_=>{}).Run(old,false,default);
        Assert.Equal("STALLED",paused.State);
        Assert.Empty(paused.Review??[]);
        var cp=await new Counter(new Fake(F(0,22,true,true,true)),db,Fast(),_=>{}).Run(paused,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(21,cp.Total);
    }


    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ConsecutiveAdditionsAcrossSmallWindowsNeedEveryLinkTwice(bool twice)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,2),1);
        var end=F(0,0,true) with {Rows=[M(3),M(4),M(1)]};
        var middle=F(2,3);
        var edge=F(0,0,false,true,true) with {Rows=[M(0),M(2),M(3)]};
        var feed=twice ? new Fake(end,end,middle,middle,edge) : new Fake(end,middle,edge);
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(twice?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(twice?5:2,cp.Total);
        Assert.Equal(0,cp.Duplicates);
        Assert.Equal(twice?3:0,cp.Recovered);
    }

    [Fact]
    public async Task EarlierEdgeAfterBigJumpAllowsBoundedRecheck()
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,21));
        var end=F(15,6,true);
        var jump=F(0,6,false,true,true) with {Rows=[..Rows(0,6),M(15)]};
        var middle=F(3,15);
        var final=F(0,6,false,true,true);
        var feed=new Fake(end,end,jump,jump,jump,jump,jump,jump,middle,final);
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(21,cp.Total);
        Assert.InRange(feed.Moves,2,5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task IgnoreOnlyGapsBeyondFrozenCutoff(bool outside)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,10));
        var later=Enumerable.Range(0,25).SelectMany(i=>new[]{F(70-i,5,true) with{Busy=true},F(70-i,5,true)});
        var frame=F(0,10,true,true,true) with {Gaps=[outside?new("id9","id10",null):new("id4","id99","id5")]};
        var feed=new Fake([..later,frame]);
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(outside?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.False(db.Has(cp.Id,M(10).Key));
    }


    [Theory]
    [InlineData("CANCELLED")]
    [InlineData("STALLED")]
    public async Task FirstNavigationFrameCannotHideEvidence(string state)
    {
        using var db=new Store(Db);
        var old=Stopped(db,Rows(0,10)) with {State=state};
        var early=F(3,5,true) with {Rows=[M(3),M(4),M(40),M(5),M(6)]};
        var full=F(0,10,true,true,true);
        var cp=await new Counter(new Fake(early,full),db,Fast(),_=>{}).Run(old,false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.Contains(M(40).Key,cp.Review!);
    }

    [Fact]
    public void CorrectionAndOrderUseParticipantScopeAndRollbackTogether()
    {
        using var db=new Store(Db);
        var rows=Rows(0,8);
        var old=db.Commit(Checkpoint.New(T) with { ParticipantScope="scope" },rows,Keys(rows),latest:Keys(rows));
        Assert.Null(db.Disagreement(old.Id,M(1),false,old.ParticipantScope));
        var voice=M(1) with {Kind="voice"};
        var wrong=M(3) with {Kind="photo",Sender="Other"};
        Assert.Throws<CoverageException>(()=>db.Commit(old,[M(10)],Keys([M(10),M(0)]),corrections:[voice,wrong]));
        Assert.Equal(old.Revision,db.Read(old.Id)!.Revision);
        Assert.False(db.Has(old.Id,M(10).Key));
        Assert.True(db.MatchesTotals(old));
        Assert.Equal("media classification",db.Disagreement(old.Id,voice,false,"scope"));
    }


    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyLegacyBackupCanOmitOrderTable(bool legacy)
    {
        var file=Path.Combine(folder,"synthetic.fchistory");
        using var db=new Store(Db);
        var old=legacy
            ? db.Commit(Checkpoint.New(T) with {State="STALLED"},Rows(0,8),[],latest:Keys(Rows(5,3)))
            : Stopped(db,Rows(0,8));
        if(legacy) old=db.Commit(old,[],Keys(Rows(0,3)));
        Assert.Equal(legacy?0:1,old.OrderWindows);
        db.BackupHistory(file);
        // Only edit a disposable synthetic backup created within this test.
        using(var sqlite=new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={file};Pooling=False"))
        {
            sqlite.Open();
            using var command=sqlite.CreateCommand();
            command.CommandText="DROP TABLE order_windows";
            command.ExecuteNonQuery();
        }
        using var copy=new Store(Path.Combine(folder,"copy.db"));
        if(!legacy)
        {
            Assert.Throws<InvalidDataException>(()=>copy.RestoreHistory(file));
            Assert.Empty(copy.Recent());
            return;
        }
        Assert.Equal(1,copy.RestoreHistory(file));
        var resumed=await new Counter(new Fake(F(0,8,true,true,true)),copy,Fast(),_=>{}).Run(copy.Read(old.Id)!,false,default);
        Assert.Equal("COMPLETED",resumed.State);
        Assert.Equal(8,resumed.Total);
    }

    [Fact]
    public async Task LateInsertionOverlappingTipSurvivesAnotherReview()
    {
        using var db=new Store(Db);
        var end=F(10,6,true);
        var edge=F(8,5);
        var late=edge with {Rows=[..Rows(8,4),M(17),M(12)]};
        var top=F(0,11,false,true,true);
        var saved=await new Counter(new Fake(end,end,end,edge,late,late,top),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",saved.State);
        Assert.Equal(Keys([M(10),M(11),M(17),..Rows(12,4)]),saved.Latest);
        var complete=top with {Rows=[..Rows(0,12),M(17),..Rows(12,4)],Bottom=true};
        var reviewed=await new Counter(new Fake(complete),db,Fast(),_=>{}).Run(saved with {State="STALLED"},false,default);
        Assert.Equal("COMPLETED",reviewed.State);
        Assert.Equal(17,reviewed.Total);
        Assert.Equal(1,reviewed.Recovered);
        Assert.Equal(0,reviewed.Duplicates);
    }

    [Fact]
    public async Task MultiWindowUpdateKeepsChronologicalOrderForReview()
    {
        using var db=new Store(Db);
        var start=Stopped(db,Rows(0,8)) with {State="COMPLETED"};
        var end=F(12,6,true);
        var updated=await new Counter(new Fake(end,end,end,F(5,10)),db,Fast(),_=>{}).Run(start,false,default,true);
        Assert.Equal("COMPLETED",updated.State);
        Assert.Equal(18,updated.Total);
        var all=F(0,18,true,true,true);
        var checkedAgain=await new Counter(new Fake(all),db,Fast(),_=>{}).Run(updated with {State="STALLED"},false,default);
        Assert.Equal("COMPLETED",checkedAgain.State);
        Assert.Equal(18,checkedAgain.Total);
        Assert.Equal(0,checkedAgain.Duplicates);
    }

}
