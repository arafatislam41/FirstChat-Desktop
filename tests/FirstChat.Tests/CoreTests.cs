using Xunit;
using Newtonsoft.Json.Linq;
using System.IO.Compression;
using Microsoft.Data.Sqlite;
namespace FirstChat.Tests;

public partial class CoreTests : IDisposable
{
    const string T = "https://www.facebook.com/messages/e2ee/t/42";
    readonly string folder = Directory.CreateTempSubdirectory("fc-test-").FullName;
    string Db => Path.Combine(folder, "test.db");
    public void Dispose()
    {
        // Windows may briefly hold the temporary SQLite file after disposal.
        // Retry sharing/lock violations only, and surface any lasting lock.
        for(int attempt=0;;attempt++)
        {
            try { Directory.Delete(folder,true); return; }
            catch(IOException error) when(OperatingSystem.IsWindows() &&
                (error.HResult & 0xffff) is 32 or 33 && attempt<5)
            {
                Thread.Sleep(25 << attempt);
            }
        }
    }
    static Item M(int i) => new("id" + i, i % 2 == 0 ? "You" : "Example", i % 2 == 0, 1700000000000 + i * 60000L, "text", "private text");
    static Item[] Rows(int begin, int n) => Enumerable.Range(begin, n).Select(M).ToArray();
    static Frame F(int b, int n, bool bottom = false, bool top = false, bool evidence = false) => new(T, Rows(b, n), bottom, top, evidence, false, false);
    sealed class Fake(params Frame[] frames) : IConversationAdapter
    {
        int i;
        public int Moves;
        public Task<Frame> ObserveAsync(string thread, CancellationToken ct) => Task.FromResult(frames[Math.Min(i++, frames.Length - 1)]);
        public Task MoveAsync(string t, string action, CancellationToken ct) { Moves++; return Task.CompletedTask; }
    }
    [Theory]
    [InlineData("photo", null)]
    [InlineData("link", "https://example.org/story")]
    [InlineData("reel", "https://www.facebook.com/share/r/demo")]
    [InlineData("reel", "https://www.instagram.com/reels/demo")]
    public void SameMediaSeparateSendsAndRepeatedPreview(string kind, string? url)
    {
        var json = new JObject { ["content"] = "same caption" };
        if (url == null) json["photos"] = new JArray(new JObject(), new JObject());
        else json["share"] = new JObject { ["link"] = url };
        var first = Importer.Parse(json, "") with { Id = "a", Mine = true };
        Assert.Equal(kind, first.Kind);
        using var db = new Store(Db);
        var cp = db.Commit(Checkpoint.New(T), [first], []);
        cp = db.Commit(cp, [first with { Kind = "text" }, first with { Id = "b" },
            first with { Id = "c", Mine = false, Sender = "Example" }], []);
        Assert.Equal(3, cp.Total);
        Assert.Equal(2, cp.Mine);
        Assert.Equal(1, cp.Other);
        Assert.Equal(1, cp.Duplicates);
        Assert.True(cp.Balanced);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingSlotSurvivesStopAndRequiresOriginalOrder(bool named)
    {
        var whole = F(0,10,true,true,true);
        var gap = whole with { Rows = whole.Rows.Where((_,i)=>i!=4).ToArray(),
            Gaps = [new("id3",named ? "id4" : null,"id5")], Busy = true };
        var seed = Checkpoint.New(T);
        using (var db = new Store(Db))
        {
            using var cancel = new CancellationTokenSource();
            var cp = await new Counter(new Fake(gap),db,Fast(),p=>{
                if (p.Session.Awaiting==1) cancel.Cancel();
            }).Run(seed,false,cancel.Token);
            Assert.Equal("CANCELLED",cp.State);
            Assert.Equal(0,cp.Total);
            Assert.Equal(1,db.Read(cp.Id)!.Awaiting);
            var report = Analytics.Compute(db,cp,false);
            Assert.Equal(1,report.Summary.Awaiting);
            Assert.Null(report.Summary.Rendering);
            Assert.Null(report.Summary.StartTip);
        }
        using var reopened = new Store(Db);
        var wrong = whole with {Rows = [M(4),..Rows(0,4),..Rows(5,5)]};
        var noMatch = new Fake(wrong);
        var frozen = await new Counter(noMatch,reopened,Fast(),_=>{}).Run(reopened.Read(seed.Id)!,false,default);
        Assert.Equal("STALLED",frozen.State);
        Assert.Equal(0,noMatch.Moves);
        Assert.Equal(0,frozen.Total);
        var arrived = whole with {Rows = [..whole.Rows,M(10)]};
        var done = await new Counter(new Fake(arrived),reopened,Fast(),_=>{}).Run(frozen,false,default);
        Assert.Equal("COMPLETED",done.State);
        Assert.Equal(10,done.Total);
        Assert.Equal(0,done.Awaiting);
        Assert.False(reopened.Has(done.Id,M(10).Key));
        Assert.Null(done.StartTip);
    }

    [Fact]
    public async Task ResumeCanReachUnrenderedRowBehindTheLastSavedEdge()
    {
        var newest = F(4,6,true);
        var complete = F(0,10,true,true,true);
        var loading = complete with {Rows = [..Rows(0,3),..Rows(4,6)], Gaps = [new("id2","id3","id4")]};
        using var db=new Store(Db);
        var stopped = await new Counter(new Fake(newest,newest,newest,loading),db,Fast(),_=>{})
            .Run(Checkpoint.New(T),false,default);
        Assert.Equal(6,stopped.Total);
        Assert.Equal(1,stopped.Awaiting);
        var cp = await new Counter(new Fake(newest,newest,newest,newest,complete),db,Fast(),_=>{})
            .Run(db.Read(stopped.Id)!,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(10,cp.Total);
        Assert.Equal(0,cp.Awaiting);
    }

    [Fact]
    public async Task UpdateWithMissingIdLeavesSavedResultIntact()
    {
        var full=F(0,8,true,true,true);
        using var db=new Store(Db);
        var done=await new Counter(new Fake(full),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        var next=full with {Rows=[..full.Rows,M(9)],Gaps=[new("id7","id8","id9")]};
        var blocked=await new Counter(new Fake(next),db,Fast(),_=>{}).Run(done,false,default,true);
        Assert.Equal("STALLED",blocked.State);
        Assert.Equal(done.Revision,db.Read(done.Id)!.Revision);
        Assert.Equal("COMPLETED",db.Read(done.Id)!.State);
        Assert.Equal(8,db.Read(done.Id)!.Total);
    }
    [Fact]
    public async Task GrowingAlbumCountsItemsOnceAcrossResumeAndBackup()
    {
        var early=F(0,8,true,true,true);
        early.Rows[2]=M(2) with {Kind="photo", PhotoCount=1};
        early.Rows[3]=M(3) with {Kind="link"};
        var later=early with {Rows=early.Rows.ToArray()};
        later.Rows[2]=early.Rows[2] with {PhotoCount=4};
        later.Rows[3]=early.Rows[3] with {Kind="reel"};
        using var db=new Store(Db);
        var result=await new Counter(new Fake(early,early,early,later),db,Fast(),_=>{})
            .Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED",result.State);
        Assert.Equal(8,result.Total);
        Assert.Equal(4,result.Photos);
        Assert.Equal(1,result.PhotoMessages);
        Assert.Equal(0,result.Links);
        Assert.Equal(1,result.Reels);
        var file=Path.Combine(folder,"album.bak");
        db.BackupHistory(file);
        using var dest=new Store(Path.Combine(folder,"copy.db"));
        Assert.Equal(1,dest.RestoreHistory(file));
        Assert.Null(dest.Disagreement(result.Id,later.Rows[2],false));
        var grown=dest.ConfirmMedia(result,later.Rows[2] with {PhotoCount=6})!;
        Assert.Equal(6,grown.Photos);
        Assert.Equal(8,grown.Total);
        Assert.Null(dest.ConfirmMedia(grown,later.Rows[2]));
    }
    [Fact]
    public async Task GroupSenderChangeDoesNotGetCertified()
    {
        using var db = new Store(Db);
        var f=F(0,8,true,true,true);
        var changed=f with { Rows=[M(0),M(1) with {Sender="SomeoneElse"},..Rows(2,6)] };
        var result=await new Counter(new Fake(f,f,f,changed),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",result.State);
        Assert.Equal("conflicting sender",db.Disagreement(result.Id,changed.Rows[1],false));
        Assert.Throws<CoverageException>(()=>MessageIdentityEngine.Merge([M(1),changed.Rows[1]]));
    }

    [Fact]
    public async Task EarlyChecksRequireStableWindowsAndResetAfterAWait()
    {
        var timing=Fast();
        for(int i=0;i<3;i++)
        {
            Assert.False(timing.CanPollEarly);
            timing.ObserveClean(true);
        }
        Assert.True(timing.CanPollEarly);
        await timing.Wait(0,default);
        Assert.True(timing.CanPollEarly);
        await timing.Wait(1,default);
        Assert.False(timing.CanPollEarly);
        for(int i=0;i<3;i++)timing.ObserveClean(true);
        timing.ObserveClean(false);
        Assert.False(timing.CanPollEarly);
    }

    [Fact]
    public void AlbumBreakdownIsValidated()
    {
        using var db=new Store(Db);
        var a=db.Commit(Checkpoint.New(T),[M(2) with { Kind="photo", PhotoCount=3 }],[]);
        Assert.True(db.MatchesTotals(a));
        Assert.False(db.MatchesTotals(a with {Photos=2}));
        Assert.False(db.MatchesTotals(a with {PhotoMessages=3}));
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TransientBeforeTheFirstCommitIsAnObligation(bool returns)
    {
        using var db = new Store(Db);
        var whole = F(0,9,true,true,true);
        var absent = whole with {Rows = [..Rows(0,4),..Rows(5,4)]};
        var witness = absent with {Transient=[["id3","id4","id5"]]};
        var result = await new Counter(new Fake(absent,witness,returns?whole:absent),db,Fast(),_=>{})
            .Run(Checkpoint.New(T),false,default);
        Assert.Equal(returns?"COMPLETED":"STALLED",result.State);
        Assert.Equal(returns?9:0,result.Total);
        Assert.Equal(returns?0:1,result.Awaiting);
    }

    [Fact]
    public async Task SeveralSlotsWithALateCallRemainOrdered()
    {
        using var db=new Store(Db);
        var full=F(0,12,true,true,true);
        var waiting=full with {Rows=[..Rows(0,3),..Rows(5,7)],
            Gaps=[new("id2","id3","id4"),new("id3","id4","id5")]};
        var call=waiting with {CallActive=true};
        var scan=await new Counter(new Fake(waiting,full,call,full),db,Fast(),_=>{})
            .Run(Checkpoint.New(T),false,default);
        Assert.Equal(12,scan.Total);
        Assert.Equal(0,scan.Awaiting);
        Assert.Equal("COMPLETED",scan.State);
        Assert.True(db.AllKnown(scan.Id,full.Rows.Select(x=>x.Key).ToArray()));
    }
    [Theory]
    [InlineData("late")]
    [InlineData("missing")]
    [InlineData("sender")]
    [InlineData("vanished")]
    [InlineData("reordered")]
    public async Task StalledRangeMustAccountForEverySavedIdBeforeRepair(string scenario)
    {
        using var db=new Store(Db);
        var whole=F(0,10,true,true,true);
        var old=whole.Rows.Where(x=>x.Id!="id6").ToArray();
        var keys=old.Select(x=>x.Key).ToArray();
        var saved=db.Commit(Checkpoint.New(T),old,keys,latest:keys);
        var stalled=await new Counter(new Fake(whole),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",stalled.State);
        Assert.Equal(1,stalled.Awaiting);
        Assert.Equal(9,stalled.Total);
        Assert.Null(Analytics.Compute(db,stalled,false).Summary.Review);
        var frame=scenario switch
        {
            "missing" => whole with {Rows=whole.Rows.Where(x=>x.Id!="id2").ToArray()},
            "sender" => whole with {Rows=whole.Rows.Select(x=>x.Id=="id3"?x with{Sender="Other person"}:x).ToArray()},
            "vanished" => whole with {Rows=old},
            "reordered" => whole with {Rows=[M(0),M(2),M(1),..Rows(3,7)]},
            _=>whole with {Rows=[..whole.Rows,M(10)]}
        };
        var done=await new Counter(new Fake(frame),db,Fast(),p=>{
            if(p.Detail.StartsWith("Rechecking saved range"))Assert.Equal(9,p.Session.Total);
        }).Run(db.Read(saved.Id)!,false,default);
        Assert.Equal(scenario=="late"?"COMPLETED":"STALLED",done.State);
        Assert.Equal(scenario=="late"?10:9,done.Total);
        Assert.Equal(scenario=="late"?0:1,done.Awaiting);
        Assert.False(db.Has(done.Id,M(10).Key));
        Assert.Equal(scenario=="late",db.Has(done.Id,M(6).Key));
    }

    [Fact]
    public async Task SecondPassSpansOverlappingWindowsAndResumesAtTheEdge()
    {
        using var db=new Store(Db);
        var original=Rows(3,17).Where(x=>x.Id!="id10").ToArray();
        var c=db.Commit(Checkpoint.New(T) with {State="STALLED"},original,Rows(3,5).Select(x=>x.Key).ToArray(),
            latest:Rows(15,5).Select(x=>x.Key).ToArray());
        var end=F(13,8,true);
        var mid=F(7,10);
        var start=F(0,12,false,true,true);
        var feed=new Fake(end,end,end,end,mid,mid,start);
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(c,false,default);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(20,cp.Total);
        Assert.Equal(1,cp.Recovered);
        Assert.Equal(0,cp.Duplicates);
        Assert.False(db.Has(cp.Id,M(20).Key));
        Assert.True(db.AllKnown(cp.Id,Rows(0,20).Select(x=>x.Key).ToArray()));
    }
    [Theory]
    [InlineData("confirmed")]
    [InlineData("vanished")]
    [InlineData("single")]
    [InlineData("changed")]
    public async Task InteriorMediaMustAgreeAcrossMovingWindows(string mode)
    {
        using var db=new Store(Db);
        var old=Rows(0,20).Where(x=>x.Id is not ("id12" or "id13")).ToArray();
        var keys=old.Select(x=>x.Key).ToArray();
        var stalled=db.Commit(Checkpoint.New(T) with {State="STALLED"},old,keys[..6],latest:keys[^8..]);
        var end=F(10,10,true) with {Rows=old[^8..]};
        var voice=M(12) with {Kind="voice"};
        var album=M(13) with {Kind="photo",PhotoCount=3};
        var reveal=F(6,11) with {Rows=[..Rows(6,6),voice,album,album,..Rows(14,3)]};
        var shifted=F(4,12) with {Rows=[..Rows(4,8),voice,album,M(14),M(15)]};
        var missing=shifted with {Rows=[..Rows(4,8),M(14),M(15)]};
        var final=F(0,10,false,true,true);
        var last=mode switch
        {
            "single" => final,
            "vanished" => missing,
            "changed" => shifted with {Rows=shifted.Rows.Select(x=>x.Id==album.Id?x with {Sender="Different"}:x).ToArray()},
            _=>shifted
        };
        var next=new Fake(end,end,end,end,reveal,mode=="vanished"?shifted:last,
            mode=="vanished"?missing:final,final);
        var result=await new Counter(next,db,Fast(),_=>{}).Run(stalled,false,default);
        bool valid=mode=="confirmed";
        Assert.Equal(valid?"COMPLETED":"STALLED",result.State);
        Assert.Equal(valid?20:18,result.Total);
        Assert.Equal(valid?2:0,result.Recovered);
        Assert.Equal(valid?1:0,result.Voices);
        Assert.Equal(valid?3:0,result.Photos);
        Assert.Equal(valid?1:0,result.Shares);
        Assert.Equal(valid?10:8,result.Latest.Length);
        Assert.Equal(0,result.Duplicates);
        Assert.Empty(db.Messages(result.Id));
        Assert.True(db.MatchesTotals(result));
    }

    [Theory]
    [InlineData("restored")]
    [InlineData("ambiguous")]
    [InlineData("overshoot")]
    [InlineData("cycle")]
    public async Task RecycledFirstRowNeedsOneProvableOrder(string scenario)
    {
        using var db=new Store(Db);
        var all=Rows(0,20);
        var cp=db.Commit(Checkpoint.New(T) with {State="STALLED"},all,
            all[..5].Select(x=>x.Key).ToArray(),latest:all[^5..].Select(x=>x.Key).ToArray());
        var end=F(10,10,true);
        // The old first visible row, 10, has been recycled. 9 and 10 both
        // precede 11 but the order of 9 and 10 is still unknown.
        var overlap=F(5,11) with {Rows=[..Rows(5,5),..Rows(11,5)]};
        var start=scenario switch {
            "ambiguous" => F(0,10,false,true,true),
            "cycle" => F(0,13,false,true,true) with {Rows=[..Rows(0,9),M(11),M(10),M(9),M(12)]},
            _=>F(0,13,false,true,true)
        };
        var feed=new Fake(end,end,scenario=="overshoot"?F(0,5):overlap,overlap,start);
        var result=await new Counter(feed,db,Fast(),_=>{}).Run(cp,false,default);
        Assert.Equal(scenario is "restored" or "overshoot"?"COMPLETED":"STALLED",result.State);
        Assert.Equal(20,result.Total);
        Assert.Equal(0,result.Duplicates);
        Assert.Equal(0,result.Restarts);
    }

    [Theory]
    [InlineData("role")]
    [InlineData("event")]
    [InlineData("sender")]
    [InlineData("repositioned")]
    [InlineData("kind")]
    [InlineData("album")]
    public async Task LastPartialViewCannotContradictAConfirmedInsertion(string conflict)
    {
        using var db=new Store(Db);
        var original=Rows(0,6);
        var keys=original.Select(x=>x.Key).ToArray();
        var saved=db.Commit(Checkpoint.New(T) with {State="STALLED"},original,keys[..2],latest:keys[^2..]);
        var extra=conflict=="album" ? M(7) with {Kind="photo",PhotoCount=1} : M(7) with {Kind="voice"};
        var tip=F(3,3,true) with {Rows=[M(3),extra,M(4),M(5)]};
        var last=conflict switch
        {
            "role"=>extra with {Mine=true},
            "event"=>extra with {Kind="missed-call"},
            "sender"=>extra with {Sender="Changed"},
            "kind"=>extra with {Kind="reel"},
            "album"=>extra with {PhotoCount=3},
            _=>extra
        };
        var edge=F(0,4,false,true,true) with
        {
            Rows=conflict=="repositioned" ? [M(0),M(1),M(2),last] : [..Rows(0,4),last]
        };
        var transition=F(2,4) with {Rows=[M(2),M(3),extra,M(4),M(5)]};
        var result=await new Counter(new Fake(tip,tip,transition,edge),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",result.State);
        Assert.Equal(6,db.Read(saved.Id)!.Total);
        Assert.False(db.Has(saved.Id,extra.Key));
        Assert.Equal(0,result.Recovered);
        Assert.Equal(0,result.Voices);
        Assert.Equal(ReviewStop.Conflict,result.LastReview?.Reason);
        Assert.Null(result.LastReview?.Missing);
    }

    [Theory]
    [InlineData("voice","text")]
    [InlineData("reel","link")]
    [InlineData("photo","photo")]
    public async Task ClippedPreviewCannotDowngradeConfirmedMedia(string kind,string preview)
    {
        using var db=new Store(Db);
        var rows=Rows(0,6);
        var keys=rows.Select(x=>x.Key).ToArray();
        var saved=db.Commit(Checkpoint.New(T) with {State="STALLED"},rows,keys[..2],latest:keys[^2..]);
        var item=M(7) with {Kind=kind,PhotoCount=kind=="photo"?3:0};
        var tip=F(3,3,true) with {Rows=[M(3),item,M(4),M(5)]};
        var edge=F(0,4,false,true,true) with {Rows=[..Rows(0,4),item with {Kind=preview,PhotoCount=0}]};
        var result=await new Counter(new Fake(tip,tip,edge),db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("COMPLETED",result.State);
        Assert.Equal(7,result.Total);
        Assert.Equal(1,result.Recovered);
        Assert.Equal(kind=="voice"?1:0,result.Voices);
        Assert.Equal(kind=="reel"?1:0,result.Reels);
        Assert.Equal(kind=="photo"?3:0,result.Photos);
        Assert.True(db.MatchesTotals(result));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingRecordAtTheOldEdgeGetsBoundedStationaryReads(bool resolves)
    {
        using var db=new Store(Db);
        var original=Rows(0,6);
        var keys=original.Select(x=>x.Key).ToArray();
        var saved=db.Commit(Checkpoint.New(T) with {State="STALLED"},original,keys[..2],latest:keys[^2..]);
        var extra=M(7) with {Kind="voice"};
        var partial=F(0,6,true,true,true) with {Rows=[M(0),M(1),M(3),extra,M(4),M(5)]};
        var whole=partial with {Rows=[..Rows(0,4),extra,M(4),M(5)]};
        var input=new Fake(partial,partial,partial,resolves?whole:partial);
        int reads=0;
        var cp=await new Counter(input,db,Fast(),p=>{
            if(p.Detail.StartsWith("Rechecking saved range")) reads++;
        }).Run(saved,false,default);
        Assert.Equal(0,input.Moves);
        if(resolves) Assert.Equal(6,reads);
        else
        {
            Assert.InRange(reads,45,65);
            Assert.InRange(cp.History!.WaitMs,105000,108000);
        }
        Assert.Equal(resolves?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(resolves?7:6,cp.Total);
        Assert.True(db.MatchesTotals(cp));
        if(resolves)
        {
            Assert.Null(cp.LastReview);
            Assert.Equal(1,cp.Voices);
            return;
        }
        var copy=Path.Combine(folder,"review.fchistory");
        Assert.Equal(1,db.BackupHistory(copy));
        using var restored=new Store(Path.Combine(folder,"restored.db"));
        Assert.Equal(1,restored.RestoreHistory(copy));
        var reopened=restored.Read(cp.Id)!;
        Assert.Equal(new ReviewSummary(5,6,1,ReviewStop.Missing),reopened.LastReview);
        Assert.Equal(1,reopened.LastReview!.Missing);
        var summary=System.Text.Json.JsonSerializer.Serialize(Analytics.Compute(restored,reopened,false).Summary);
        Assert.DoesNotContain(extra.Key,summary);
        Assert.DoesNotContain(M(2).Key,summary);
        Assert.DoesNotContain("private text",summary);
        var verified=await new Counter(new Fake(whole),restored,Fast(),_=>{}).Run(reopened,false,default);
        Assert.Equal("COMPLETED",verified.State);
        Assert.Null(restored.Read(cp.Id)!.LastReview);
        Assert.Equal(7,verified.Total);
        Assert.Equal(0,verified.Duplicates);
    }

    [Fact]
    public async Task PartialTraversalNeverCallsUnvisitedRecordsMissing()
    {
        using var db=new Store(Db);
        var rows=Rows(0,20);
        var keys=rows.Select(x=>x.Key).ToArray();
        var saved=db.Commit(Checkpoint.New(T) with {State="STALLED"},rows,keys[..4],latest:keys[^4..]);
        var partial=F(12,8,true);
        var feed=new Fake(partial,partial,F(0,4));
        var cp=await new Counter(feed,db,Fast(),_=>{}).Run(saved,false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(new ReviewSummary(8,20,0,ReviewStop.Overlap),cp.LastReview);
        Assert.Null(cp.LastReview!.Missing);
        Assert.Equal(20,cp.Total);
    }

    [Fact]
    public async Task CancellingRecheckKeepsOriginalTotalAndReview()
    {
        using var db=new Store(Db);
        var rows=Rows(0,8);
        var keys=rows.Select(x=>x.Key).ToArray();
        var c=db.Commit(Checkpoint.New(T) with {State="STALLED"},rows,keys,latest:keys);
        using var stop=new CancellationTokenSource();
        var cp=await new Counter(new Fake(F(0,8,true,true,true)),db,Fast(),p=>{
            if(p.Detail.StartsWith("Rechecking saved range"))stop.Cancel();
        }).Run(c,false,stop.Token);
        Assert.Equal("CANCELLED",cp.State);
        Assert.Equal(8,cp.Total);
        Assert.NotNull(db.Read(c.Id)!.Review);
        Assert.Equal(keys,cp.Previous);
    }

    sealed class ReplaySavedRange(int limit) : IConversationAdapter
    {
        readonly int size=limit;
        int end=limit;
        public Task<Frame> ObserveAsync(string route,CancellationToken token)
        {
            int from=Math.Max(0,end-40);
            var f=F(from,end-from,end==size,from==0,from==0) with {Position=from,Height=size};
            return Task.FromResult(f);
        }
        public Task MoveAsync(string route,string action,CancellationToken token)
        {
            end=action switch
            {
                "older" or "careful" => Math.Max(40,end-10),
                "latest" => size,
                "backtrack" => Math.Min(size,end+10),
                _ => throw new InvalidOperationException()
            };
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task LargeReviewRejectsLaterArrivalsAndRepairsTwoInteriorRecords()
    {
        const int n=4800, edge=12;
        using var store=new Store(Db);
        var old=Rows(edge,n-edge).Where(x=>x.Id!="id211" && x.Id!="id3555").ToArray();
        var seed=Checkpoint.New(T) with {State="STALLED", Review=[M(211).Key]};
        var s=store.Commit(seed,old,old.Take(35).Select(x=>x.Key).ToArray(),
            latest:old.TakeLast(15).Select(x=>x.Key).ToArray());
        bool checkedAll=false;
        var cp=await new Counter(new ReplaySavedRange(n+65),store,Fast(),p=>{
            if (p.Detail.StartsWith("Rechecking saved range"))
            {
                Assert.Equal(old.Length,p.Session.Total);
                if(p.Detail.EndsWith($"{old.Length}/{old.Length}")) checkedAll=true;
            }
        }).Run(s,false,default);
        Assert.True(checkedAll);
        Assert.Equal("COMPLETED",cp.State);
        Assert.Equal(n,cp.Total);
        Assert.Equal(2,cp.Recovered);
        Assert.Equal(0,cp.Duplicates);
        Assert.Equal(0,cp.Awaiting);
        Assert.True(store.AllKnown(cp.Id,Rows(0,n).Select(x=>x.Key).ToArray()));
        Assert.False(store.Has(cp.Id,M(n).Key));
    }
    static ScanControl Fast() => new() { Delay = (_, ct) => Task.CompletedTask };
    [Theory]
    [InlineData("https://www.facebook.com/messages/t/1", true)]
    [InlineData(T, true)]
    [InlineData("https://www.messenger.com/t/test", true)]
    [InlineData("https://facebook.com.example.org/messages/t/1", false)]
    [InlineData("http://facebook.com/messages/t/1", false)]
    [InlineData("https://example.com/t/1", false)]
    [InlineData("https://www.facebook.com/login", false)]
    [InlineData("https://www.facebook.com:4430/messages/t/1", false)]
    public void Routes(string path, bool allowed) => Assert.Equal(allowed, Token.Thread(path) != null);
    [Theory]
    [InlineData("photos", "photo")]
    [InlineData("videos", "video")]
    [InlineData("gifs", "gif")]
    [InlineData("audio_files", "voice")]
    [InlineData("files", "file")]
    [InlineData("attachments", "attachment")]
    public void CaptionAndManyAttachments(string prop, string kind)
    {
        var json = new JObject { ["content"] = "caption", [prop] = new JArray(new JObject(), new JObject()) };
        Assert.Equal(kind, Importer.Parse(json, "").Kind);
    }
    [Theory]
    [InlineData("unsent")]
    [InlineData("deleted")]
    [InlineData("system")]
    [InlineData("reaction")]
    [InlineData("missed-call")]
    [InlineData("video-call")]
    [InlineData("audio-call")]
    public void Events(string kind)
    {
        var item = Importer.Parse(new JObject { ["type"] = kind }, "");
        Assert.Equal(kind, item.Kind); Assert.True(item.Event);
    }
    [Theory]
    [InlineData("message_1.json", true)]
    [InlineData("a/message_1.json", true)]
    [InlineData("../out", false)]
    [InlineData(@"c:\test", false)]
    [InlineData("/root", false)]
    public void Archives(string name, bool safe) => Assert.Equal(safe, Importer.SafeEntry(name));
    [Fact]
    public void MultipleIdenticalWithoutIds()
    {
        var hi = new Item(null, "A", false, null, "text", "Hi"); var a = Enumerable.Repeat(hi.Key, 3).ToArray();
        Assert.Equal(3, MessageIdentityEngine.Align([], a).Take);
        Assert.Equal(0, MessageIdentityEngine.Align(a, a).Take);
        Assert.True(MessageIdentityEngine.Align(a, a).Uncertain);
    }
    [Fact] public void Batches() { Assert.Equal(2, MessageIdentityEngine.Align(["Ic", "Id", "Ie"], ["Ia", "Ib", "Ic", "Id"]).Take); }
    [Fact] public void InteriorOverlap() { var m = MessageIdentityEngine.Align(["I1", "I2", "I3", "I4"], ["I0", "I2", "I3"]); Assert.True(m.Gap); Assert.True(m.Uncertain); Assert.Equal(0, m.Take); }
    [Fact] public void ReversedAnchorFails() { Assert.True(MessageIdentityEngine.Align(["I1", "I2", "I3"], ["I0", "I3", "I2"]).Gap); }
    [Fact] public void Gap() { Assert.True(MessageIdentityEngine.Align(["Ia"], ["Ib"]).Gap); }
    [Fact]
    public void MissingSenderAndDuplicate()
    {
        using var store = new Store(Db);
        var cp = store.Commit(Checkpoint.New(T), [M(0), M(0), M(1), M(2) with { Mine = false, Sender = null }], []);
        Assert.True(cp.Balanced); Assert.Equal((3L, 1L, 1L, 1L, 1L), (cp.Total, cp.Mine, cp.Other, cp.Unknown, cp.Duplicates));
    }
    [Fact]
    public void CheckpointAndRollback()
    {
        var c = Checkpoint.New(T);
        using (var store = new Store(Db))
        {
            c = store.Commit(c, Rows(0, 1), ["x"]);
            Assert.Throws<InvalidDataException>(() => store.Commit(c, [M(1), M(2) with { Kind = "invalid" }], []));
            Assert.False(store.Has(c.Id, M(1).Key));
            Assert.Throws<InvalidOperationException>(() => store.Commit(c with { Total = 0 }, [], []));
        }
        using (var restored = new Store(Db)) { Assert.Equal(1, restored.Read(c.Id)!.Total); Assert.Equal(1, restored.Commit(c, Rows(0, 1), []).Total); }
        var contents = System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(Db)); Assert.DoesNotContain("private text", contents); Assert.DoesNotContain(T, contents);
    }
    [Fact]
    public void VersionForwardGuard()
    {
        using (var conn = new SqliteConnection("Pooling=False;Data Source=" + Db)) { conn.Open(); using var cmd = conn.CreateCommand(); cmd.CommandText = "PRAGMA user_version=3"; cmd.ExecuteNonQuery(); }
        Assert.Throws<InvalidDataException>(() => new Store(Db));
    }
    [Fact] public void FreshSchemaReopens() { using (var s = new Store(Db)) s.Setting("k", "v"); using var reopened = new Store(Db); Assert.Equal("v", reopened.Setting("k")); }
    [Fact]
    public async Task SlowEmptyThenRecovery()
    {
        using var store = new Store(Db); var first = F(3, 5, true); var fake = new Fake(F(0, 0), first with { Busy = true }, first, first, first, F(0, 5, false, true, true));
        var cp = await new Counter(fake, store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(8, cp.Total); Assert.Equal(4, cp.Other); Assert.Equal("COMPLETED", cp.State);
    }
    [Fact]
    public async Task NeverAcceptFalseStart()
    {
        using var store = new Store(Db); var f = new Fake(F(1, 1, true, true, false));
        var cp = await new Counter(f, store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal("STALLED", cp.State);
    }
    [Fact]
    public async Task RejectSwitch()
    {
        using var store = new Store(Db); var f = new Fake(F(0, 1) with { Route = T + "1" });
        var cp = await new Counter(f, store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default); Assert.Equal("WAITING_FOR_CONVERSATION", cp.State);
    }
    [Fact]
    public async Task MissingSegment()
    {
        using var store = new Store(Db); var end = F(8, 3, true);
        var cp = await new Counter(new Fake(end, end, end, F(0, 2, false, true, true)), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(3, cp.Total); Assert.Equal("STALLED", cp.State);
    }
    [Fact]
    public async Task ReopenAndSeek()
    {
        var end = F(6, 5, true); var cp = Checkpoint.New(T);
        using (var s = new Store(Db)) cp = s.Commit(cp, end.Rows, end.Rows.Select(x => x.Key).ToArray());
        using var store = new Store(Db);
        var result = await new Counter(new Fake(end, end, end, F(3, 6), F(0, 6, false, true, true)), store, Fast(), _ => { }).Run(store.Read(cp.Id)!, false, default);
        Assert.Equal(11, result.Total); Assert.Equal("COMPLETED", result.State);
    }
    [Fact]
    public async Task NewArrivalsExcluded()
    {
        var end = F(4, 4, true); using var store = new Store(Db);
        var result = await new Counter(new Fake(end, end, end, F(0, 10, false, true, true)), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(8, result.Total);
    }
    [Fact]
    public async Task Increment()
    {
        using var store = new Store(Db); var rows = Rows(0, 5); var keys = rows.Select(x => x.Key).ToArray();
        var start = store.Commit(Checkpoint.New(T) with { State = "COMPLETED", Latest = keys }, rows, keys);
        var cp = await new Counter(new Fake(F(2, 6, true)), store, Fast(), _ => { }).Run(start, false, default, true);
        Assert.Equal(8, cp.Total); Assert.Equal(4, cp.Mine);
    }
    [Fact]
    public async Task ArrivalDuringStartupAndDuringCall()
    {
        using var store = new Store(Db);
        var end = F(4, 4, true);
        var top = F(0, 11, false, true, true);
        var cp = await new Counter(new Fake(end, F(4, 5, true), F(4, 6, true),
            top with { Busy = true }, top), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(8, cp.Total);
        Assert.Equal(M(7).Key, cp.Latest[^1]);
        Assert.False(store.Has(cp.Id, M(8).Key));
        var updated = await new Counter(new Fake(F(3, 8, true)), store, Fast(), _ => { }).Run(cp, false, default, true);
        Assert.Equal(11, updated.Total);
        Assert.Equal("COMPLETED", updated.State);
    }
    [Fact]
    public async Task ReacquireAfterJumpWithNewArrivals()
    {
        using var store = new Store(Db);
        var end = F(6, 5, true);
        var bad = F(20, 5, true);
        var latest = F(7, 7, true);
        var top = F(0, 6, false, true, true);
        var fake = new Fake(end, end, end, F(3, 6), bad, bad, bad, bad,
            latest, latest, latest, F(3, 7), top);
        var frozen = new List<long>();
        var cp = await new Counter(fake, store, Fast(), p =>
        {
            if (p.Session.State == "RECOVERING") frozen.Add(p.Session.Total);
        }).Run(Checkpoint.New(T), false, default);
        Assert.NotEmpty(frozen);
        Assert.All(frozen, x => Assert.Equal(8, x));
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(11, cp.Total);
        Assert.Equal(M(10).Key, cp.Latest[^1]);
        Assert.False(store.Has(cp.Id, M(11).Key));
        Assert.False(store.Has(cp.Id, M(20).Key));
    }
    [Fact]
    public async Task ReopenAfterInterruptionAndRejectStaleWriter()
    {
        var end = F(6, 5, true);
        Checkpoint saved;
        using (var db = new Store(Db))
        using (var cancel = new CancellationTokenSource())
        {
            saved = await new Counter(new Fake(end, end, end, F(3, 6)), db, Fast(), p =>
            {
                if (p.Session.Total == 8) cancel.Cancel();
            }).Run(Checkpoint.New(T), false, cancel.Token);
        }
        using var store = new Store(Db);
        var current = store.Read(saved.Id)!;
        Assert.Equal("CANCELLED", current.State);
        Assert.Equal(M(3).Key, current.Previous[0]);
        var newer = F(6, 8, true);
        var cp = await new Counter(new Fake(newer, newer, newer, F(3, 6), F(0, 6, false, true, true)),
            store, Fast(), _ => { }).Run(current, false, default);
        Assert.Equal(11, cp.Total);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Throws<InvalidOperationException>(() => store.Save(saved));
        Assert.Equal(11, store.Read(cp.Id)!.Total);
        Assert.False(store.Has(cp.Id, M(11).Key));
    }
    [Fact]
    public async Task UncertainRowsNeverIncreaseCount()
    {
        using var store = new Store(Db);
        var end = F(4, 4, true);
        var bad = F(0, 8, false, true, true) with { Rows = [M(0) with { Id = null }, M(4), M(5)] };
        var cp = await new Counter(new Fake(end, end, end, bad), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal("STALLED", cp.State);
        Assert.Equal(4, cp.Total);
        Assert.Equal(M(4).Key, cp.Previous[0]);
    }
    [Fact]
    public async Task VoicesCountOnceAndCallsRemainEvents()
    {
        using var store = new Store(Db);
        var v = M(0) with { Kind = "voice" };
        var frame = F(0, 4, true, true, true) with
        {
            Rows = [v, v, M(1) with { Kind = "voice" },
            M(2) with { Kind = "video-call" }, M(3) with { Kind = "missed-call" }, M(4),
            M(5) with { Id = null, Kind = "audio-call" }]
        };
        var cp = await new Counter(new Fake(frame), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        var a = Analytics.Compute(store, cp, false);
        Assert.Equal(3, cp.Total);
        Assert.Equal(2, cp.Mine);
        Assert.Equal(2, cp.Voices);
        Assert.Equal(2, cp.Calls);
        Assert.Equal(2, a.Types["voice"]);
        Assert.Equal(2, a.Events.Values.Sum());
        Assert.True(cp.Balanced);
    }
    [Theory]
    [InlineData("voice_note")]
    [InlineData("audio_message")]
    public void VoiceExport(string type)
    {
        Assert.Equal("voice", Importer.Parse(new JObject { ["type"] = type }, "").Kind);
    }
    [Fact]
    public async Task RepeatedJumpsAndCallsAcrossLongHistory()
    {
        using var store = new Store(Db);
        var end = F(990, 10, true);
        List<Frame> frames = [end, end, end];
        for (int first = 985; first >= 0; first -= 5)
        {
            if (first % 200 == 0)
            {
                var popup = F(2000, 8, true) with { CallActive = true };
                frames.Add(popup);
                frames.AddRange(Enumerable.Repeat(F(2000, 8, true), 4));
                frames.AddRange(Enumerable.Repeat(F(995, 15, true), 3));
                for (int seek = 990; seek > first; seek -= 5) frames.Add(F(seek, 10));
            }
            frames.Add(F(first, 10, false, first == 0, first == 0));
        }
        var cp = await new Counter(new Fake(frames.ToArray()), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(1000, cp.Total);
        Assert.Equal(500, cp.Mine);
        Assert.Equal(0, cp.Duplicates);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(M(999).Key, cp.Latest[^1]);
    }
    [Fact]
    public void EncryptedTextIsOptionalAtomicAndRemovable()
    {
        using var db = new Store(Db);
        var off = db.Commit(Checkpoint.New(T), [M(1)], []);
        Assert.Empty(db.Messages(off.Id));
        db.LogText = true;
        var on = db.Commit(Checkpoint.New(T), [M(0), M(0), M(1) with { Kind = "audio-call" }], []);
        Assert.Equal("private text", Assert.Single(db.Messages(on.Id)));
        Assert.Throws<InvalidDataException>(() => db.Commit(on, [M(2), M(3) with { Kind = "invalid" }], []));
        Assert.Single(db.Messages(on.Id));
        db.Dispose();
        foreach (var path in Directory.EnumerateFiles(folder)) Assert.DoesNotContain("private text", System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(path)));
        using var reopened = new Store(Db) { LogText = true };
        Assert.Single(reopened.Messages(on.Id));
        reopened.DeleteMessages(on.Id);
        Assert.Empty(reopened.Messages(on.Id));
        Assert.Equal(1, reopened.Read(on.Id)!.Total);
        var another = reopened.Commit(Checkpoint.New(T), [M(2)], []);
        reopened.Forget(another.Id);
        Assert.Empty(reopened.Messages(another.Id));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HybridVerifiesRolesAndLeavesSourceUntouched(bool conflict)
    {
        using var db = new Store(Db);
        var archive = db.Commit(Checkpoint.New("export:demo", "Import") with { State = "COMPLETED" }, Rows(0, 5), []);
        var seed = db.SeedHybrid(archive.Id, T);
        var live = F(2, 6, true);
        if (conflict) live.Rows[1] = M(3) with { Mine = true };
        var result = await new Counter(new Fake(live), db, Fast(), _ => { }).Run(seed with { State = "COMPLETED" }, false, default, true);
        Assert.Equal(conflict ? "STALLED" : "COMPLETED", result.State);
        Assert.Equal(conflict ? 5 : 8, result.Total);
        Assert.Equal(5, db.Read(archive.Id)!.Total);
        if (!conflict) Assert.Equal(2, Analytics.Compute(db, result, false).People.Count);
    }
    [Fact]
    public void RejectAmbiguousArchive()
    {
        using var db = new Store(Db);
        var c = db.Commit(Checkpoint.New("export:demo", "Import") with { State = "COMPLETED" }, [M(1), M(2), M(3) with { Time = M(2).Time }], []);
        Assert.Throws<InvalidDataException>(() => db.SeedHybrid(c.Id, T));
    }
    [Fact]
    public async Task ResumeDoesNotHideLateInteriorRow()
    {
        using var db = new Store(Db);
        var full = F(0, 10, true, true, true);
        var rows = full.Rows.Where(x => x.Id != M(6).Id).ToArray();
        var keys = rows.Select(x => x.Key).ToArray();
        var c = db.Commit(Checkpoint.New(T), rows, keys, latest: keys);
        var result = await new Counter(new Fake(full), db, Fast(), _ => { }).Run(c, false, default);
        Assert.Equal("STALLED", result.State);
        Assert.Equal(9, result.Total);
    }
    [Fact]
    public async Task ObserverBudgetPreservesCoverage()
    {
        using var db = new Store(Db);
        var end = F(10, 10, true);
        var fake = new Fake(end, end, end, F(5, 10), F(0, 10, false, true, true));
        var ctl = Fast();
        int wakes = 0;
        ctl.Settle = (ms, token) => { wakes++; return Task.CompletedTask; };
        var cp = await new Counter(fake, db, ctl, _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.True(wakes >= 2);
        Assert.Equal(20, cp.Total);
        Assert.Equal(3, cp.Batches);
        Assert.Equal(3, db.Read(cp.Id)!.Anchors!.Length);
        Assert.Null(Analytics.Compute(db, cp, false).Summary.Anchors);
    }
    sealed class Jump(params Frame[] frames) : IPositionHint, IConversationAdapter
    {
        readonly Fake fake = new(frames);
        public int Attempts;
        public Task<Frame> ObserveAsync(string route, CancellationToken ct) => fake.ObserveAsync(route, ct);
        public Task MoveAsync(string route, string action, CancellationToken ct) => fake.MoveAsync(route, action, ct);
        public Task<bool> Restore(string route, double position, double height, CancellationToken ct)
        {
            Attempts++;
            Assert.Equal(360, position);
            Assert.Equal(720, height);
            return Task.FromResult(true);
        }
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PositionHintRequiresIdentityProof(bool matches)
    {
        using var db = new Store(Db);
        var end = F(3, 5, true) with { Position = 360, Height = 720 };
        var jump = F(10, 5);
        var f = new Jump(end, end, end, jump, matches ? F(0, 6, false, true, true) : jump);
        var cp = await new Counter(f, db, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(1, f.Attempts);
        Assert.Equal(matches ? "COMPLETED" : "STALLED", cp.State);
        Assert.Equal(matches ? 8 : 5, cp.Total);
        Assert.False(db.Has(cp.Id, M(10).Key));
    }

    [Theory]
    [InlineData("missed-call")]
    [InlineData("video-call")]
    public async Task ChangedTypeCannotSilentlyComplete(string kind)
    {
        using var db = new Store(Db);
        var early = F(0, 10, true, true, true);
        var final = F(0, 10, true, true, true);
        final.Rows[3] = M(3) with { Kind = kind };
        var result = await new Counter(new Fake(early, early, early, final), db, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal("STALLED", result.State);
    }
    [Fact]
    public async Task RecoveryCrossesOnlyKnownDisjointWindows()
    {
        using var db = new Store(Db);
        var end = F(20, 6, true);
        var cp = db.Commit(Checkpoint.New(T), Rows(3, 23), Rows(3, 6).Select(x => x.Key).ToArray(), latest: end.Rows.Select(x => x.Key).ToArray());
        var fake = new Fake(end, end, end, F(11, 6), F(0, 8, false, true, true));
        var result = await new Counter(fake, db, Fast(), p =>
        {
            if (p.Detail.StartsWith("Crossing")) Assert.Equal(23, p.Session.Total);
        }).Run(cp, false, default);
        Assert.Equal("COMPLETED", result.State);
        Assert.Equal(26, result.Total);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public async Task ConfirmedVoiceChangesTypeWithoutChangingTheTotal(int players)
    {
        using var db = new Store(Db);
        var early = F(0, 10, true, true, true);
        var full = F(0, 10, true, true, true);
        for (var i = 4; i < 4 + players; i++) full.Rows[i] = M(i) with { Kind = "voice" };
        var result = await new Counter(new Fake(early, early, early, full), db, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
        Assert.Equal("COMPLETED", result.State);
        Assert.Equal(10, result.Total);
        Assert.Equal(players, result.Voices);
        Assert.Equal(players, Analytics.Compute(db, result, false).Types["voice"]);
        Assert.Null(db.ConfirmVoice(result, full.Rows[4]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResumeChecksVoiceAndRejectsWrongSender(bool senderChanged)
    {
        using var db = new Store(Db);
        var start = F(0, 8, true, true, true);
        var keys = start.Rows.Select(r => r.Key).ToArray();
        var saved = db.Commit(Checkpoint.New(T), start.Rows, keys, latest: keys);
        start.Rows[4] = M(4) with { Kind = "voice", Mine = !senderChanged, Sender = senderChanged ? "Other" : "You" };
        var cp = await new Counter(new Fake(start), db, Fast(), _ => { }).Run(saved, false, default);
        Assert.Equal(senderChanged ? "STALLED" : "COMPLETED", cp.State);
        Assert.Equal(senderChanged ? 0 : 1, cp.Voices);
        Assert.Equal(8, cp.Total);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResumeHandlesRemountedOrDelayedPlayers(bool alreadyCounted)
    {
        using var db = new Store(Db);
        var plain = F(0, 8, true, true, true);
        var players = F(0, 8, true, true, true);
        for (int i = 1; i <= 6; i++) players.Rows[i] = M(i) with { Kind = "voice" };
        var keys = plain.Rows.Select(r => r.Key).ToArray();
        var saved = db.Commit(Checkpoint.New(T), alreadyCounted ? players.Rows : plain.Rows, keys, latest: keys);
        var feed = alreadyCounted ? new Fake(plain, plain, plain, players) : new Fake(players);
        var result = await new Counter(feed, db, Fast(), _ => { }).Run(saved, false, default);
        Assert.Equal("COMPLETED", result.State);
        Assert.Equal(6, result.Voices);
        Assert.Equal(8, result.Total);
    }
    [Fact]
    public async Task TransientNavigationWindowDoesNotReplaceSavedCutoff()
    {
        using var db = new Store(Db);
        var end = F(3, 8, true);
        var keys = end.Rows.Select(x => x.Key).ToArray();
        var saved = db.Commit(Checkpoint.New(T), end.Rows, keys, latest: keys);
        var fake = new Fake(F(80, 10, true), end, end, end, end, F(0, 8, false, true, true));
        var cp = await new Counter(fake, db, Fast(), _ => { }).Run(saved, false, default);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(11, cp.Total);
        Assert.Equal(keys, cp.Latest);
        Assert.False(db.Has(cp.Id, M(89).Key));
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LostEdgeRequiresEveryUnseenId(bool different)
    {
        using var db = new Store(Db);
        var end = F(7, 5, true);
        var saved = db.Commit(Checkpoint.New(T), Rows(4, 8), Rows(4, 6).Select(x => x.Key).ToArray(), latest: end.Rows.Select(x => x.Key).ToArray());
        var partly = F(3, 7) with { Rows = [M(different ? 24 : 3), M(5), M(6), M(7), M(8), M(9)] };
        var fake = new Fake(end, end, end, partly, F(0, 10, false, true, true));
        var cp = await new Counter(fake, db, Fast(), _ => { }).Run(saved, false, default);
        Assert.Equal(different ? "STALLED" : "COMPLETED", cp.State);
        Assert.Equal(different ? 8 : 12, cp.Total);
    }
    [Fact]
    public async Task RetainUnseenIdAcrossARecycledWindow()
    {
        using var db = new Store(Db);
        var end = F(7, 5, true);
        var saved = db.Commit(Checkpoint.New(T), Rows(4, 8), Rows(4, 6).Select(x => x.Key).ToArray(), latest: end.Rows.Select(x => x.Key).ToArray());
        var partly = F(3, 7) with { Rows = [M(3), M(5), M(6), M(7), M(8), M(9)] };
        var fake = new Fake(end, end, end, partly, F(5, 5), F(0, 10, false, true, true));
        var cp = await new Counter(fake, db, Fast(), _ => { }).Run(saved, false, default);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(12, cp.Total);
    }
    [Fact]
    public async Task LateRowsAtEveryPosition()
    {
        using var store = new Store(Db);
        foreach (int missing in Enumerable.Range(0, 9))
        {
            var whole = F(0, 10, true, true, true);
            whole.Rows[7] = M(7) with { Kind = "voice" };
            var early = whole with { Rows = whole.Rows.Where((_, i) => i != missing).ToArray() };
            var cp = await new Counter(new Fake(early, early, early, whole), store, Fast(), _ => { }).Run(Checkpoint.New(T), false, default);
            Assert.Equal("COMPLETED", cp.State);
            Assert.Equal(10, cp.Total);
            Assert.Equal(1, Analytics.Compute(store, cp, false).Types["voice"]);
        }
    }
    [Fact]
    public async Task LongCallFreezesWithoutScrollingOrTimingOut()
    {
        using var store = new Store(Db);
        var end = F(3, 5, true);
        var overlay = F(50, 10, true) with { Busy = true, CallActive = true };
        var fake = new Fake([end, end, end, .. Enumerable.Repeat(overlay, 90), F(0, 10, false, true, true)]);
        var waiting = new List<long>();
        var cp = await new Counter(fake, store, Fast(), p =>
        {
            if (p.Session.State == "RECOVERING") waiting.Add(p.Session.Total);
        }).Run(Checkpoint.New(T), false, default);
        Assert.Equal(90, waiting.Count);
        Assert.All(waiting, n => Assert.Equal(5, n));
        Assert.Equal(0, fake.Moves);
        Assert.Equal(8, cp.Total);
        Assert.Equal("COMPLETED", cp.State);
    }
    [Fact]
    public async Task UpdateAcrossWindowsOnlyAddsNewRows()
    {
        using var store = new Store(Db);
        var rows = Rows(0, 5);
        var keys = rows.Select(x => x.Key).ToArray();
        var prior = store.Commit(Checkpoint.New(T) with { State = "COMPLETED", Latest = keys }, rows, keys);
        var end = F(7, 6, true);
        var fake = new Fake(end, end, end, F(4, 6), F(1, 6));
        var cp = await new Counter(fake, store, Fast(), _ => { }).Run(prior, false, default, true);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(13, cp.Total);
        Assert.Equal(0, cp.Duplicates);
    }
    [Fact]
    public async Task RefuseResumeWithChangedAnchorSequence()
    {
        using var store = new Store(Db);
        var rows = Rows(4, 4);
        var keys = rows.Select(x => x.Key).ToArray();
        var saved = store.Commit(Checkpoint.New(T) with { Latest = keys }, rows, keys);
        var mismatch = F(0, 8, true) with { Rows = [M(3), M(4), M(6), M(5), M(7)] };
        var cp = await new Counter(new Fake(mismatch), store, Fast(), _ => { }).Run(saved, false, default);
        Assert.Equal("STALLED", cp.State);
        Assert.Equal(4, cp.Total);
        Assert.Equal(keys, store.Read(cp.Id)!.Previous);
        Assert.False(store.Has(cp.Id, M(3).Key));
    }
    [Fact]
    public async Task CancelWhilePaused()
    {
        using var store = new Store(Db); using var cancel = new CancellationTokenSource(50);
        var cp = await new Counter(new Fake(F(0, 1, true)), store, new() { Paused = true }, _ => { }).Run(Checkpoint.New(T), false, cancel.Token);
        Assert.Equal("CANCELLED", cp.State);
    }
    [Fact]
    public void BengaliExport()
    {
        var file = Path.Combine(folder, "message_1.json");
        File.WriteAllText(file, """{"thread_path":"demo","messages":[{"id":"1","sender_name":"আমি","content":"হ্যালো"},{"id":"1","content":"হ্যালো"},{"id":"2","photos":[{},{}]},{"id":"3","replied_to_message":{"id":"1"}},{"id":"4","is_edited":true}]}""");
        using var store = new Store(Db); var cp = Importer.Analyze([file], store, "আমি", true, _ => { }, default);
        Assert.Equal(4, cp.Total); Assert.Equal(1, cp.Mine); Assert.Equal(1, cp.Duplicates);
        Assert.Equal(1, Analytics.Compute(store, cp, false).Types["reply"]);
    }
    [Fact]
    public void MixedExport()
    {
        var file = Path.Combine(folder, "test.zip");
        using (var z = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            for (int i = 1; i <= 2; i++) { using var writer = new StreamWriter(z.CreateEntry($"message_{i}.json").Open()); writer.Write("{\"thread_id\":" + i + ",\"messages\":[]}"); }
        }
        using var store = new Store(Db);
        Assert.Throws<InvalidDataException>(() => Importer.Analyze([file], store, "", false, _ => { }, default));
        Assert.Empty(store.Recent());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public async Task TransientInteriorMessageSurvivesReopen(int index)
    {
        var all = F(0, 10, true, true, true);
        var partial = all with { Rows = all.Rows.Where((_, i) => i != index).ToArray() };
        Checkpoint cp;
        using (var db = new Store(Db))
        {
            cp = await new Counter(new Fake(partial, partial, partial, all, partial), db, Fast(), _=>{}).Run(Checkpoint.New(T), false, default);
            Assert.NotEqual("COMPLETED", cp.State);
            Assert.Equal(9, cp.Total);
        }
        using var reopened = new Store(Db);
        var retry = await new Counter(new Fake(partial), reopened, Fast(), _=>{}).Run(reopened.Read(cp.Id)!, false, default);
        Assert.NotEqual("COMPLETED", retry.State);
        var recovered = await new Counter(new Fake(all), reopened, Fast(), _=>{}).Run(reopened.Read(cp.Id)!, false, default);
        Assert.Equal("COMPLETED", recovered.State);
        Assert.Equal(10, recovered.Total);
        Assert.Equal(1, recovered.Recovered);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DuplicatePlayerOrderDoesNotChangeClassification(bool reverse)
    {
        using var db = new Store(Db);
        var v = M(1) with { Kind = "voice" };
        var frame = F(0,3,true,true,true) with { Rows = [M(0), reverse ? v : M(1), reverse ? M(1) : v, M(2)] };
        var cp = await new Counter(new Fake(frame),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal(3, cp.Total);
        Assert.Equal(1, cp.Voices);
    }
    [Fact]
    public async Task LateSharesAreClassifiedWithoutIncreasingMessageCount()
    {
        using var db = new Store(Db);
        var f = F(0,10,true,true,true);
        var g = F(0,10,true,true,true);
        g.Rows[3] = M(3) with { Kind="reel" };
        g.Rows[4] = M(4) with { Kind="photo" };
        g.Rows[5] = M(5) with { Kind="link" };
        var cp = await new Counter(new Fake(f,f,f,g),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("COMPLETED", cp.State);
        Assert.Equal(10, cp.Total);
        Assert.Equal(3, cp.Shares);
        Assert.Equal(1, Analytics.Compute(db, cp, false).Types["reel"]);
    }
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ImportHonoursTextChoice(bool enabled)
    {
        using var db = new Store(Db) { LogText = enabled };
        var file = Path.Combine(folder, "message_1.json");
        File.WriteAllText(file, """{"thread_path":"demo","messages":[{"id":"1","sender_name":"You","content":"নমুনা"},{"id":"1","sender_name":"You","content":"নমুনা"}]}""");
        var cp = Importer.Analyze([file],db,"You",false,_=>{},default);
        Assert.Equal(1, cp.Total);
        if (enabled) Assert.Equal("নমুনা",Assert.Single(db.Messages(cp.Id)));
        else Assert.Empty(db.Messages(cp.Id));
    }

    [Fact]
    public void HistoryBackupRestoresMissingSessionsOnly()
    {
        string backup = Path.Combine(folder,"test.fchistory");
        using var source = new Store(Db) {LogText=true};
        source.Setting("selected", T);
        var a = source.Commit(Checkpoint.New(T),Rows(0,5),[]);
        Assert.Equal(1,source.BackupHistory(backup));
        Assert.Throws<IOException>(()=>source.BackupHistory(backup));
        using var target = new Store(Path.Combine(folder,"other.db"));
        Assert.Equal(1,target.RestoreHistory(backup));
        Assert.Null(target.Setting("selected"));
        Assert.Equal(5,target.Messages(a.Id).Length);
        var b=target.Commit(target.Read(a.Id)!,Rows(5,3),[]);
        Assert.Equal(0,target.RestoreHistory(backup));
        Assert.Equal(8,target.Read(a.Id)!.Total);
        Assert.Throws<InvalidOperationException>(()=>target.Save(a));
        target.Forget(b.Id);
        Assert.Throws<InvalidOperationException>(()=>target.Save(b));
    }
    [Fact]
    public void RejectStaleClassificationWithTheSameTotal()
    {
        using var db=new Store(Db);
        var early=db.Commit(Checkpoint.New(T),Rows(0,4),[]);
        var corrected=db.ConfirmMedia(early,M(2) with {Kind="voice"})!;
        Assert.Throws<InvalidOperationException>(()=>db.Save(early));
        Assert.True(db.MatchesTotals(corrected));
    }
    [Fact]
    public async Task PendingEvidenceIsExcludedFromReports()
    {
        using var db = new Store(Db);
        var full=F(0,8,true,true,true);
        var early=full with {Rows=full.Rows.Where((_,i)=>i!=4).ToArray()};
        using var stop=new CancellationTokenSource();
        var c=await new Counter(new Fake(early,early,early,full),db,Fast(),p=>{
            if(p.Session.PendingCount>0)stop.Cancel();
        }).Run(Checkpoint.New(T),false,stop.Token);
        Assert.Equal(1,db.Read(c.Id)!.PendingCount);
        var report=Analytics.Compute(db,c,false);
        Assert.Null(report.Summary.Pending);
        Assert.Null(report.Summary.PendingProof);
        Assert.DoesNotContain(M(4).Key,System.Text.Json.JsonSerializer.Serialize(report));
    }
    [Fact]
    public void ImportDuplicateMediaAndAlbum()
    {
        using var db = new Store(Db);
        var file = Path.Combine(folder, "message_1.json");
        File.WriteAllText(file, """{"thread_path":"demo","messages":[{"id":"1","sender_name":"You","content":"sample"},{"id":"1","sender_name":"You","audio_files":[{}]},{"id":"2","sender_name":"You","photos":[{},{},{},{},{}]}]}""");
        var cp=Importer.Analyze([file],db,"You",false,_=>{},default);
        Assert.Equal(2,cp.Total);
        Assert.Equal(1,cp.Voices);
        Assert.Equal(5,cp.Photos);
        Assert.Equal(1,cp.Shares);
        Assert.True(db.MatchesTotals(cp));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ObserveRemovedBetweenPolls(bool reappears)
    {
        using var db = new Store(Db);
        var f=F(0,8,true,true,true);
        var shortFrame=f with { Rows=f.Rows.Where((_,i)=>i!=4).ToArray() };
        var witness=shortFrame with { Transient=[["id3","id4","id5"]] };
        var cp=await new Counter(new Fake(shortFrame,shortFrame,shortFrame,witness,reappears?f:shortFrame),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal(reappears?"COMPLETED":"STALLED",cp.State);
        Assert.Equal(reappears?8:7,cp.Total);
        Assert.Equal(reappears?0:1,cp.PendingCount);
    }
    [Fact]
    public async Task LegacyCheckpointAndUnknownAuthorAreVisible()
    {
        using var db=new Store(Db);
        var old = db.Commit(Checkpoint.New(T) with { Protocol=0 },Rows(0,4),[]);
        Assert.Contains("Older",Analytics.Compute(db,old,false).Coverage);
        var f=F(0,5,true,true,true);
        f.Rows[1]=M(1) with { Sender=null };
        var cp=await new Counter(new Fake(f),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal(1,cp.Unknown);
        Assert.Contains("unknown",Analytics.Compute(db,cp,false).Coverage);
    }

    [Fact]
    public void ConflictingMediaBatchRollsBack()
    {
        using var db = new Store(Db);
        var cp = db.Commit(Checkpoint.New(T),Rows(0,4),[]);
        Assert.Null(db.ConfirmBatch(cp,[M(0) with {Kind="photo"},M(1) with {Kind="voice",Mine=true}]));
        Assert.Equal(0,db.Read(cp.Id)!.Corrections);
        Assert.True(db.MatchesTotals(cp));
    }
    [Fact]
    public async Task DisappearingIdDuringPlayerUpdatePreventsCompletion()
    {
        using var db = new Store(Db);
        var shortFrame=F(0,6,true,true,true);
        var changed=shortFrame with {Rows=[M(0),M(1) with {Kind="voice"},M(9),..Rows(2,4)]};
        var cp=await new Counter(new Fake(shortFrame,shortFrame,shortFrame,changed,shortFrame),db,Fast(),_=>{}).Run(Checkpoint.New(T),false,default);
        Assert.Equal("STALLED",cp.State);
        Assert.Equal(6,cp.Total);
        Assert.Equal(1,cp.PendingCount);
    }
    [Fact]
    public void DiskLimitDoesNotAdvanceCheckpoint()
    {
        Checkpoint saved;
        using (var db = new Store(Db))
        {
            saved=db.Commit(Checkpoint.New(T),Rows(0,10),[]);
            // Limit only this synthetic connection. Never fill the host disk.
            var field=typeof(Store).GetField("db",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!;
            using var limit=((SqliteConnection)field.GetValue(db)!).CreateCommand();
            limit.CommandText="PRAGMA max_page_count=1";
            limit.ExecuteScalar();
            var error=Assert.Throws<SqliteException>(()=>db.Commit(saved,Rows(10,2000),[]));
            Assert.Equal(13,error.SqliteErrorCode);
        }
        using var restored=new Store(Db);
        Assert.Equal(saved.Total,restored.Read(saved.Id)!.Total);
        Assert.True(restored.MatchesTotals(saved));
    }
    [Fact]
    public void FailedRestoreNeverPartiallyImportsHistory()
    {
        var path=Path.Combine(folder,"invalid.fchistory");
        using(var db=new Store(path))
        {
            db.Commit(Checkpoint.New(T),Rows(0,10),[]);
            db.Commit(Checkpoint.New(T),Rows(0,4),[]);
        }
        using(var conn=new SqliteConnection("Pooling=False;Data Source="+path))
        {
            conn.Open();
            using var cmd=conn.CreateCommand();
            cmd.CommandText="DELETE FROM records WHERE session=(SELECT id FROM sessions LIMIT 1)";
            cmd.ExecuteNonQuery();
        }
        using var target=new Store(Db);
        Assert.Throws<InvalidDataException>(()=>target.RestoreHistory(path));
        Assert.Empty(target.Recent());
    }
}
