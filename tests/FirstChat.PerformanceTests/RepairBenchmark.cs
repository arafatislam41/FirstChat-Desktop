using FirstChat;
using Microsoft.Data.Sqlite;
using System.Diagnostics;
using System.Text.Json;

// Real SQLite writes, full synthetic range reviews and history backups.
// No browser, clock delays or existing database files are involved.
static class RepairBenchmark
{
    const string Thread="https://fixture.invalid/t/test";
    const int Stride=10;
    static Item Row(int i) => new("synthetic-"+i, i%2==0?"You":"Other", i%2==0, null, "text");

    sealed class Feed(List<Item> rows) : IConversationAdapter
    {
        int end=rows.Count;
        int Start => Math.Max(0,end-200);

        public Task<Frame> ObserveAsync(string thread,CancellationToken ct) =>
            Task.FromResult(new Frame(thread,rows.GetRange(Start,end-Start).ToArray(),
                end==rows.Count,Start==0,Start==0,false,false));

        public Task MoveAsync(string thread,string action,CancellationToken ct)
        {
            if(action!="older" || Start==0) throw new InvalidDataException("Unexpected navigation");
            end=Start+20;
            return Task.CompletedTask;
        }
    }

    public static async Task Run(int size,string folder)
    {
        if(size<1000 || size%Stride!=0) throw new ArgumentOutOfRangeException(nameof(size));
        var file=Path.Combine(folder,"repair.db");
        using var db=new Store(file);
        var rows=Enumerable.Range(0,size).Select(Row).ToList();
        var cp=Checkpoint.New(Thread);
        for(int i=size-Stride;i>=0;i-=Stride)
        {
            var batch=rows.GetRange(i,Stride);
            var edge=rows.GetRange(i,Math.Min(size-i,Stride+3)).Select(x=>x.Key).ToArray();
            cp=db.Commit(cp,batch,edge,latest:cp.Latest.Length==0 ? edge : null);
        }
        using var read=new SqliteConnection(new SqliteConnectionStringBuilder {
            DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false
        }.ToString());
        read.Open();
        using var stats=read.CreateCommand();
        stats.CommandText="""
            SELECT count(*),sum(json_array_length(ids)),sum(length(CAST(ids AS BLOB))),
                   (SELECT page_size FROM pragma_page_size)*(SELECT page_count FROM pragma_page_count)
            FROM order_windows
            """;
        var control=new ScanControl {Delay=(_,_)=>Task.CompletedTask};
        long reviewMs=0,allocated=0;
        for(int repair=0;repair<=10;repair++)
        {
            if(repair>0)
            {
                rows.Insert(size/2,Row(size+repair));
                var sw=Stopwatch.StartNew();
                long before=GC.GetAllocatedBytesForCurrentThread();
                cp=await new Counter(new Feed(rows),db,control,_=>{}).Run(cp with {State="STALLED"},false,default);
                allocated+=GC.GetAllocatedBytesForCurrentThread()-before;
                reviewMs+=sw.ElapsedMilliseconds;
                if(cp.State!="COMPLETED" || cp.Total!=rows.Count || cp.Recovered!=repair || cp.Duplicates!=0 ||
                    cp.Awaiting!=0 || !db.MatchesTotals(cp) || !db.Has(cp.Id,Row(size+repair).Key))
                    throw new InvalidDataException($"Repair {repair} failed at size {size}, state {cp.State}");
            }
            if(repair is not (0 or 1 or 5 or 10)) continue;
            long windows,ids,orderBytes,databaseBytes;
            using(var values=stats.ExecuteReader())
            {
                if(!values.Read()) throw new InvalidDataException("Missing order statistics");
                windows=values.GetInt64(0);
                ids=values.GetInt64(1);
                orderBytes=values.GetInt64(2);
                databaseBytes=values.GetInt64(3);
            }
            if(windows!=cp.OrderWindows) throw new InvalidDataException("Missing order windows");
            var backup=Path.Combine(folder,$"synthetic-{repair}.fchistory");
            var watch=Stopwatch.StartNew();
            if(db.BackupHistory(backup)!=1) throw new InvalidDataException("Backup did not contain one session");
            watch.Stop();
            Console.WriteLine(JsonSerializer.Serialize(new {size,repair,windows,ids,orderBytes,databaseBytes,
                reviewMs,allocated,backupMs=watch.ElapsedMilliseconds,backupBytes=new FileInfo(backup).Length}));
        }
    }
}
