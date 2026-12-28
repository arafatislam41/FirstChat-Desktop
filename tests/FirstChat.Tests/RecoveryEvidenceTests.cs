using Xunit;
namespace FirstChat.Tests;

public partial class CoreTests
{
    [Theory]
    [InlineData("STALLED")]
    [InlineData("CANCELLED")]
    public async Task EvidenceRecyclingAfterCutoffDoesNotBlockSavedInterval(string state)
    {
        using var db=new Store(Db);
        var saved=Stopped(db,Rows(0,6)) with {State=state};
        var later=F(0,6,true,true,true) with {Rows=[..Rows(0,6),M(8),M(7)],Transient=[["id5","id6","id7"]]};
        var cp=await new Counter(new Fake(later,later with {Transient=null}),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(6,cp.Total);
        Assert.Equal(0,cp.Awaiting);
        Assert.False(db.AnyKnown(cp.Id,Keys(Rows(6,3))));
    }

    [Fact]
    public async Task EvidenceRecycledIdOutsideBothNeighboursIsNotARecovery()
    {
        using var db=new Store(Db);
        var moved=F(0,0,true,true,true) with {Rows=[M(1),M(0),M(7),M(2)],Transient=[["id0","id1","id2"]]};
        var cp=await new Counter(new Fake(moved,moved with {Transient=null}),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(0,cp.Total);
        Assert.Equal(1,cp.Awaiting);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EvidenceOrderDeltasPreserveEveryAnchorAcrossBackup(bool legacy)
    {
        using var db=new Store(Db);
        var original=Rows(0,24);
        var saved=legacy
            ? db.Commit(Checkpoint.New(T) with {State="STALLED"},original,[],latest:Keys(original[^3..]))
            : Stopped(db,original);
        if(legacy) saved=db.Commit(saved,[],Keys(original[..3]));
        var frame=F(0,24,true,true,true) with {Rows=[..original[..7],M(30),M(7),M(31),..original[8..15],M(32),..original[15..]]};
        var first=await new Counter(new Fake(frame),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",first.State);
        Assert.Equal(27,first.Total);
        var again=frame with {Rows=[..frame.Rows[..8],M(33),..frame.Rows[8..]]};
        var second=await new Counter(new Fake(again),db,Fast(),_=>{}).Run(first with {State="STALLED"},false,default);
        Assert.Equal("COMPLETED",second.State);
        Assert.Equal(28,second.Total);
        Assert.Equal(4,second.Recovered);
        var path=Path.Combine(folder,"synthetic.fchistory");
        db.BackupHistory(path);
        using var copy=new Store(Path.Combine(folder,"copy.db"));
        Assert.Equal(1,copy.RestoreHistory(path));
        var resumed=await new Counter(new Fake(again),copy,Fast(),_=>{}).Run(copy.Read(second.Id)! with {State="STALLED"},false,default);
        Assert.Equal("COMPLETED",resumed.State);
        Assert.Equal(28,resumed.Total);
        var reordered=again with { Rows=again.Rows.ToArray() };
        (reordered.Rows[7],reordered.Rows[8])=(reordered.Rows[8],reordered.Rows[7]);
        var rejected=await new Counter(new Fake(reordered),copy,Fast(),_=>{}).Run(resumed with {State="STALLED"},false,default);
        Assert.Equal(ReviewStop.Order,rejected.LastReview?.Reason);
        Assert.Equal(28,rejected.Total);
        using var sql=new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        sql.Open();
        using var command=sql.CreateCommand();
        command.CommandText="SELECT json_array_length(ids) FROM order_windows ORDER BY ordinal";
        using var reader=command.ExecuteReader();
        var sizes=new List<int>();
        while(reader.Read()) sizes.Add(reader.GetInt32(0));
        // The two adjacent insertions share one endpoint. The separate
        // insertion requires two more. Legacy saves first need a full proof.
        Assert.Equal(legacy ? new[]{27,3} : new[]{24,8,3}, sizes);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("returned")]
    [InlineData("wrong-side")]
    [InlineData("replacement-missing")]
    public async Task EvidenceAfterCallKeepsRecycledId(string scenario)
    {
        using var db=new Store(Db);
        var frame=F(0,3,true,true,true);
        var call=frame with {Busy=true,CallActive=true};
        var after=frame with {Rows=[M(0),M(7),M(2)],Transient=[["id0","id1","id2"]]};
        var final=frame with {Rows=scenario switch {
            "returned"=>[M(0),M(1),M(7),M(2)],
            "wrong-side"=>[M(1),M(0),M(7),M(2)],
            "replacement-missing"=>frame.Rows,
            _=>after.Rows
        }};
        var cp=await new Counter(new Fake(call,after,final),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal(scenario=="returned"?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(scenario=="returned"?4:0,cp.Total);
        Assert.Equal(scenario=="returned"?0:1,cp.Awaiting);
        Assert.Equal(0,cp.Duplicates);
        if(scenario!="returned")
        {
            var held=db.Read(cp.Id)!;
            Assert.Equal(M(1).Key,Assert.Single(held.Rendering!).Id);
            var fixedFrame=frame with {Rows=[M(0),M(1),M(7),M(2)]};
            var done=await new Counter(new Fake(fixedFrame),db,Fast(),_=>{}).Run(held,false,default);
            Assert.Equal("COMPLETED",done.State);
            Assert.Equal(4,done.Total);
        }
    }

    [Fact]
    public async Task EvidenceReplacementCannotEraseOtherCandidateOnRestart()
    {
        using var db=new Store(Db);
        var compact=F(0,3,true,true,true) with {Rows=[M(0),M(2)]};
        var after=compact with {Rows=[M(0),M(7),M(2)],Transient=[["id0","id1","id2"]]};
        var incomplete=F(0,3,true,true,true);
        var paused=await new Counter(new Fake(compact,compact,compact,after,incomplete),db,Fast(),_=>{})
            .Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",paused.State);
        Assert.Equal(2,paused.Total);
        var held=await new Counter(new Fake(incomplete),db,Fast(),_=>{}).Run(db.Read(paused.Id)!,false,default);
        Assert.Equal("STALLED",held.State);
        Assert.Equal(2,held.Total);
        var full=incomplete with {Rows=[M(0),M(1),M(7),M(2)]};
        var result=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(db.Read(held.Id)!,false,default);
        Assert.Equal("COMPLETED",result.State);
        Assert.Equal(4,result.Total);
        Assert.Equal(0,result.Awaiting);
    }

    [Theory]
    [InlineData("old-only")]
    [InlineData("new-only")]
    [InlineData("moved")]
    public async Task EvidenceDuringSavedReviewSurvivesAnotherReopen(string scenario)
    {
        using var db=new Store(Db);
        var original=Stopped(db,[M(0),M(2),M(3)]);
        var full=F(0,4,true,true,true) with {Rows=[M(0),M(1),M(7),M(2),M(3)]};
        var recycled=full with {Rows=[M(0),M(7),M(2),M(3)],Transient=[["id0","id1","id2"]]};
        var incomplete=full with {Rows=scenario switch
        {
            "old-only"=>Rows(0,4),
            "new-only"=>recycled.Rows,
            _=>[M(0),M(1),M(2),M(7),M(3)]
        }};
        var paused=await new Counter(new Fake(recycled,incomplete),db,Fast(),_=>{}).Run(original,false,default);
        Assert.Equal("STALLED",paused.State);
        Assert.Equal(3,paused.Total);
        var retry=await new Counter(new Fake(incomplete),db,Fast(),_=>{}).Run(db.Read(original.Id)!,false,default);
        Assert.Equal("STALLED",retry.State);
        Assert.Equal(3,retry.Total);
        var done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(db.Read(original.Id)!,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(5,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.Equal(0,done.Duplicates);
    }

    static async Task<Checkpoint> StopAfterInsertion(Store db,Frame initial,Frame changed)
    {
        using var stop=new CancellationTokenSource();
        var cp=await new Counter(new Fake(initial,initial,initial,changed),db,Fast(),p=>{
            if(p.Session.PendingCount>0) stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Equal("CANCELLED",cp.State);
        Assert.Equal(1,cp.PendingCount);
        return db.Read(cp.Id)!;
    }

    [Theory]
    [InlineData("preview",5)]
    [InlineData("extra",6)]
    [InlineData("extra-before",6)]
    [InlineData("moved",4)]
    [InlineData("disappeared",4)]
    [InlineData("conflict",4)]
    public async Task EvidencePendingWindowPreservesRichestCompatibleObservation(string scenario,int total)
    {
        using var db=new Store(Db);
        var voice=M(1) with {Kind="voice"};
        var initial=F(0,4,true,true,true) with {Rows=[M(0),voice,M(2),M(3)]};
        var changed=initial with {Rows=[M(0),voice,M(5),M(2),M(3)]};
        var pending=await StopAfterInsertion(db,initial,changed);
        Assert.NotNull(pending.PendingKinds);
        var end=F(0,0,true) with {Rows=[voice,M(5),M(2),M(3)]};
        var clipped=F(0,0,false,true,true) with {Rows=[M(0),M(1),M(5)]};
        var expanded=initial with {Rows=[M(0),voice,M(5),M(6),M(2),M(3)]};
        var feed=scenario switch {
            "preview"=>new Fake(end,end,clipped),
            "extra"=>new Fake(expanded),
            "extra-before"=>new Fake(expanded with {Rows=[M(0),voice,M(6),M(5),M(2),M(3)]}),
            "moved"=>new Fake(expanded with {Rows=[M(0),voice,M(6),M(2),M(5),M(3)]}),
            "disappeared"=>new Fake(expanded,initial),
            _=>new Fake(end,end,clipped with {Rows=[M(0),M(1) with {Kind="photo"},M(5)]})
        };
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(pending,false,default);
        Assert.Equal(total>4?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(total,cp.Total);
        Assert.Equal(1,cp.Voices);
        Assert.Equal(total-4,cp.Recovered);
        Assert.Equal(total==4?1:0,cp.PendingCount);
        Assert.Equal(total>4,db.Has(cp.Id,M(5).Key));
        Assert.Equal(total==6,db.Has(cp.Id,M(6).Key));
        Assert.True(db.MatchesTotals(cp));
    }

    [Theory]
    [InlineData("CANCELLED",4)]
    [InlineData("STALLED",4)]
    [InlineData("CANCELLED",5)]
    [InlineData("STALLED",5)]
    public async Task EvidenceLegacyAlbumResumeRespectsSavedProtocol(string state,int version)
    {
        using var db=new Store(Db);
        var photo=M(1) with {Kind="photo",PhotoCount=1};
        Item[] original=[M(0),photo,M(2)];
        var saved=db.Commit(Checkpoint.New(T) with {Protocol=version,State=state},original,Keys(original),latest:Keys(original));
        var grown=F(0,3,true,true,true) with {Rows=[M(0),photo with {PhotoCount=2},M(2)]};
        var cp=await new Counter(new Fake(grown),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(version,cp.Protocol);
        Assert.Equal(3,cp.Total);
        Assert.Equal(version>=5?2:1,cp.Photos);
        Assert.Equal(version>=5?1:0,cp.Corrections);
        Assert.True(db.MatchesTotals(cp));
    }

    [Theory]
    [InlineData("present")]
    [InlineData("wrong-gap")]
    [InlineData("absent")]
    public async Task EvidenceTransientInsertionSurvivesSmallerViewport(string scenario)
    {
        using var db=new Store(Db);
        var initial=F(0,6,true,true,true);
        var saved=await StopAfterInsertion(db,initial,initial with {Transient=[["id2","id8","id3"]]});
        Assert.Null(saved.PendingKinds);
        Assert.Null(saved.PendingProof);
        var end=F(2,4,true) with { Rows=scenario switch {
            "present"=>[M(2),M(8),M(3),M(4),M(5)],
            "wrong-gap"=>[M(2),M(3),M(8),M(4),M(5)],
            _=>Rows(2,4)
        }};
        var start=F(0,4,false,true,true);
        if(scenario=="present") start=start with {Rows=[M(0),M(1),M(2),M(8),M(3)]};
        var cp=await new Counter(new Fake(end,end,start),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal(scenario=="present"?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(scenario=="present"?7:6,cp.Total);
        Assert.Equal(scenario=="present"?0:1,cp.PendingCount);
        Assert.Equal(0,cp.Duplicates);
    }
}
