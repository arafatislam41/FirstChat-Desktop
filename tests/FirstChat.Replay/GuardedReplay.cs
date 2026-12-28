using FirstChat;
using System.IO;
using System.Diagnostics;
using System.Windows;
using Frame = FirstChat.Frame;

partial class Probe
{
    class Transfer(Browser host, int size, int lateMs, int stride) : IConversationAdapter, IHistoryGuard
    {
        readonly int count=size;
        int end=size;
        bool blocked;
        public int moves, reads;
        public Task<HistoryBlock> CheckHistoryAsync(string route,CancellationToken token) =>
            host.CheckHistoryAsync(route,token);
        public async Task<Frame> ObserveAsync(string route, CancellationToken token)
        {
            if(++reads>count+80)throw new Exception("loop");
            var f = await host.ObserveAsync(route,token);
            blocked=f.Busy || f.Block!=HistoryBlock.None || f.Gaps is {Length:>0};
            return f with {Bottom=end==count,Top=end==40,Evidence=end==40,Position=end-40};
        }
        public async Task MoveAsync(string route,string action,CancellationToken token)
        {
            if(blocked) throw new InvalidDataException("Moved while waiting for the missing row");
            if(!new[]{"older","careful","backtrack","latest"}.Contains(action))throw new Exception("direction");
            end=action=="latest"?count:action=="backtrack"?Math.Min(count,end+stride):Math.Max(40,end-stride);moves++;
            // Recycle the same elements. m59 may leave the window without ever becoming visible.
            // No host network requests, credentials, or live conversation.
            var js="(()=>{const first="+(end-40)+",late="+(count-41)+",lag="+lateMs+";"+
                "if("+moves+"===1)globalThis.tZero=performance.now();"+
                "Array.from(log.querySelectorAll('div')).forEach((n,j)=>{n.dataset.messageId='m'+(first+j);n.style.display='';"+
                "if(lag && first+j===late){const left=lag-(performance.now()-tZero);if(left>0){n.style.display='none';setTimeout(()=>{if(n.dataset.messageId==='m'+late)n.style.display=''},left)}}});})()";
            await host.View.Dispatcher.InvokeAsync(()=>host.View.ExecuteScriptAsync(js)).Task.Unwrap();
        }
    }
    static async Task GuardedReplay(Browser host, Store store, bool pairs, bool slowHistory)
    {
        async Task Measure(int size, int lag, bool fast, int pair)
        {
            await host.FixturePage(Diagnostics.Fixture(40, size-40));
            var feed = new Transfer(host,size,lag,10);
            long waits = 0;
            var control = new ScanControl { Interval=600 };
            control.Settle = async (ms,ct) =>
            {
                var sw = Stopwatch.StartNew();
                await host.Settle(Route,ms,ct,fast && control.CanPollEarly);
                waits += sw.ElapsedMilliseconds;
            };
            var timer = Stopwatch.StartNew();
            var cp = await Task.Run(()=>new Counter(feed,store,control,_=>{}).Run(Checkpoint.New(Route),false,default));
            long elapsed = timer.ElapsedMilliseconds;
            var expected = Enumerable.Range(0,size).Select(i=>"I"+Token.Hash("m"+i)).ToArray();
            bool exact = cp.State=="COMPLETED" && cp.Total==size && cp.Mine==size/2 && cp.Other==size/2 &&
                store.AllKnown(cp.Id,expected) && cp.Duplicates==0 && store.MatchesTotals(cp);
            Log($"pair={pair} n={size} lag={lag} fast={fast} state={cp.State} total={cp.Total} exact={exact} ms={elapsed} waitsMs={waits} reads={feed.reads} moves={feed.moves} historyWaitMs={cp.History?.WaitMs}");
            if (!exact) throw new InvalidDataException("Incorrect or incomplete replay");
            if(slowHistory && (elapsed<lag || cp.History?.WaitMs is not >=85000 || feed.moves!=6))
                throw new InvalidDataException("Long wait was not exercised");
        }
        if(slowHistory)
        {
            await Measure(100,90000,true,0);
            return;
        }
        if (!pairs)
        {
            await Measure(100,2000,false,0);
            await Measure(100,1350,true,0);
            await Measure(100,2000,true,0);
            await Measure(100,5000,true,0);
            return;
        }
        for(int i=1;i<=30;i++)
        foreach(int size in new[]{1000,10000})
        foreach(bool fast in new[]{i%2==0,i%2!=0}) await Measure(size,0,fast,i);
    }
}
