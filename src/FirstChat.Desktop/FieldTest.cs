#if FIELDTEST
namespace FirstChat;
// Developer-only, requires an explicit user-selected conversation. Never packaged.
internal static class FieldTest{
 internal static async Task Run(string[] args){
 string output=Path.Combine(AppContext.BaseDirectory,"field.log");
 void Log(string code)=>File.AppendAllText(output,DateTime.UtcNow.ToString("HH:mm:ss")+" "+code+Environment.NewLine);
 var window=new MessengerWindow(Paths.Root){Width=Math.Min(1400,SystemParameters.WorkArea.Width),CanExit=true,ShowActivated=false,ShowInTaskbar=false};
 try{
 bool limited=args.Contains("--limited");
 bool review=limited && args.Contains("--review-copy");
 var local=Path.Combine(AppContext.BaseDirectory,"isolated-count.db");
 Checkpoint? sample=null;
 var vm=limited?null:new Coordinator();
 if(vm!=null)vm.Settings.Names=false;
 string? selected=vm?.Selected;
 if(limited){
     // Field testing must not prune or migrate the user's history.
     using var source=new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder{
         DataSource=Paths.Db,Mode=Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
     source.Open();
     using var command=source.CreateCommand();
     command.CommandText="SELECT data FROM settings WHERE k='selected'";
     if(command.ExecuteScalar() is byte[] data)selected=Vault.Open(data);
 }
 if(string.IsNullOrEmpty(selected)||Token.Thread(selected)!=selected){Log("No explicit selection");return;}
 string? resumeId=null;
 if(!limited && args.Contains("--resume-selected")){
 var matches=vm!.History.Where(x=>x.Mode=="Count"&&x.Thread==selected&&(x.State=="CANCELLED" || x.State=="STALLED") &&
 args.Contains("--total="+x.Total)&&Enumerable.Range(-5,11).Any(d=>args.Contains("--saved="+(x.Updated+d)))).ToList();
 if(matches.Count!=1){Log("No matching stopped checkpoint");return;}
 if(!args.Contains("--fresh-control")) resumeId=matches.Single().Id;
 Log("Verified stopped checkpoint and selected conversation");
 }
 if(limited && !review){
     var previous=args.SingleOrDefault(a=>a.StartsWith("--prior="))?[8..];
     if(previous==null || !File.Exists(previous)){ Log("Missing prior sample");return; }
     using var prior=new Microsoft.Data.Sqlite.SqliteConnection(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder{
         DataSource=previous,Mode=Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly,Pooling=false}.ToString());
     prior.Open();
     using var check=prior.CreateCommand();
     check.CommandText="SELECT data FROM sessions WHERE state='CANCELLED' ORDER BY updated DESC LIMIT 1";
     if(check.ExecuteScalar() is not byte[] saved ||
         JsonSerializer.Deserialize<Checkpoint>(Vault.Open(saved))?.Thread!=selected){
         Log("Selection changed. Test skipped.");return;
     }
     Log("Prior sample matched the selected conversation");
 }
 if(review){
         if(!File.Exists(local)){Log("Missing test copy");return;}
         using var copy=new Store(local);
         sample=copy.Recent().SingleOrDefault();
         if(sample==null || sample.Thread!=selected || sample.State!="STALLED" || sample.Mode!="Count" ||
             sample.Logged!=0 || !copy.MatchesTotals(sample)){Log("Ineligible sample");return;}
         Log($"Isolated snapshot verified total={sample.Total} edge={sample.Previous.Length} tip={sample.Latest.Length}");
 }
 window.Busy=true;window.Show();await window.Start(false);
 var host=window.Host;
 if(!host.Ready){Log("WebView2 unavailable");return;}
 host.View.CoreWebView2.Navigate(selected);
 bool ready=false;
 for(int i=0;i<60;i++){
 await Task.Delay(1000);
 if(host.Current==selected){
 try{await host.MoveAsync(selected,"check",default);ready=true;break;}catch(CoverageException){}
 }
 }
 if(!ready){Log("No selected transcript");return;}
 await Task.Delay(2500);
 var batch=await host.ObserveAsync(selected,default);
 Log($"Confirmed stored selection. Records={batch.Rows.Length} stable={batch.Rows.Count(x=>x.Stable)} self={batch.Rows.Count(x=>x.Mine)} unknown={batch.Rows.Count(x=>x.Role==0)}");
 if(args.Contains("--hide"))window.Hide();
 if(args.Contains("--limited")){
    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(review?2400:150));
    async Task<Checkpoint> Count(Checkpoint start,long cap){
        using var stop=CancellationTokenSource.CreateLinkedTokenSource(limit.Token);
        using var db=new Store(local);
        var ctrl=new ScanControl{Interval=600};
        ctrl.Settle=(ms,ct)=>host.Settle(selected,ms,ct,ctrl.CanPollEarly);
        int reads=0;
        var cp=await new Counter(host,db,ctrl,p=>{
            if(++reads%40==0 || p.Session.State=="STALLED" || p.Detail.StartsWith("Review stopped:"))
                Log($"phase={p.Session.State} total={p.Session.Total} pending={p.Session.Awaiting} "+
                    (p.Detail.StartsWith("Rechecking saved range ") || p.Detail.StartsWith("Review stopped:") || p.Session.State=="STALLED" ? p.Detail : ""));
            if(p.Session.Total>=cap)stop.Cancel();
        }).Run(start,false,stop.Token);
        if(db.Messages(cp.Id).Length!=0 || !db.MatchesTotals(cp) || !cp.Balanced)
           throw new InvalidDataException("Check failed");
        Log($"Saved state={cp.State} total={cp.Total} unknown={cp.Unknown} voice={cp.Voices} shares={cp.Shares} pending={cp.Awaiting} totalsVerified=True log=off");
        return cp;
    }
    if (review && sample!=null){
        var checkedRange=await Count(sample,sample.Total+24);
        Log($"Recheck complete={checkedRange.Review==null} recovered={checkedRange.Recovered-sample.Recovered} advanced={checkedRange.Total>sample.Total && checkedRange.Id==sample.Id}");
        return;
    }
    var first=await Count(Checkpoint.New(selected),160);
    if(first.State!="CANCELLED" || limit.IsCancellationRequested || first.Total==0)return;
    Checkpoint saved;
    using(var db=new Store(local)) saved=db.Read(first.Id)!;
    if(saved.Thread!=selected || saved.Total!=first.Total || host.Current!=selected)return;
    await host.MoveAsync(selected,"latest",limit.Token);
    await Task.Delay(800,limit.Token);
    var second=await Count(saved,saved.Total+90);
    Log($"Resume delta={second.Total-first.Total} verified={second.Total>first.Total && second.Id==first.Id}");
    return;
 }
 if(vm==null)return;
 if(args.Contains("--find")){
 var timer=Stopwatch.StartNew();
 var find=vm.Run(new(selected,"custom",Words:"আসসালামু আলাইকুম"),host,null,"");
 string last="";
 while(!find.IsCompleted){
 await Task.Delay(1000);
 var phase=vm.Last?.State;
 if(phase!=null&&phase!=last){Log("Finder "+phase);last=phase;}
 if((phase=="STALLED"||phase=="READING_RESULTS")&&host.Current==selected)Log(await host.View.ExecuteScriptAsync("""
 (()=>{let input=document.querySelector('input[placeholder="Search in conversation"], input[aria-label="Search in conversation"]');
 const labels=[...document.querySelectorAll('[role=status]')].map(x=>x.textContent.trim());
 const text=document.body.innerText;return {known:labels.filter(x=>x.length>0).map(x=>[x.replace(/[^0-9\s]/g,'_').slice(0,20),/result/i.test(x),/ফলাফল/.test(x),/loading/i.test(x)]),input:!!input,on:!!input?.value,statusKinds:labels.map(x=>[x.length,/results/i.test(x),/messages/i.test(x),/search/i.test(x)]).slice(-6),heading:document.querySelectorAll("h3").length,hidden:document.hidden,empty:labels.some(x=>/^no (messages|results)/i.test(x)),emptyBody:/no (messages|results|matches)/i.test(text),count:labels.map(x=>x.match(/^(\d+) results?$/i)?.[1]).filter(Boolean).slice(0,2),hasRows:document.querySelectorAll('[role=button] abbr').length,hasAlt:document.querySelectorAll('[role=button] [role=heading]').length}})()
 """));
 if(phase is "STALLED"||timer.Elapsed.TotalSeconds>110)vm.Cancel();
 }
 Log("Find result "+(await find)?.State);return;
 }
 if(!args.Contains("--count"))return;
 string lastDetail="";
 vm.PropertyChanged+=(_,e)=>{if(e.PropertyName=="Message"&&vm.Message!=lastDetail){lastDetail=vm.Message;
 if(lastDetail.StartsWith("STALLED")||lastDetail.StartsWith("RECOVERING"))Log(lastDetail);}};
 var task=vm.Run(new(selected,"Count",resumeId),host,null,"");
 var time=Stopwatch.StartNew();int step=0;
 while(!task.IsCompleted){
 await Task.Delay(3000);step++;
 if(step<=5||step%10==0){var f=await host.ObserveAsync(selected,default);
 if(f.Top&&host.Current==selected)Log(await host.View.ExecuteScriptAsync("""
 (()=>{const e=document.querySelector('[role=log]'); const s=e?.innerText||'';return {restricted:/missing messages|history is unavailable|sync your messages|restore messages|enter your pin|secure storage/i.test(s),header:!!e?.querySelector('h2,h3,header'),loading:!!e?.querySelector('[role=progressbar]'),hidden:document.hidden}})()
 """));Log($"pos={f.Position} height={f.Height} top={f.Top} bottom={f.Bottom} mounted={f.Rows.Length} reverse={f.Reverse}");}
 if(step==4)vm.Pause(true);if(step==6)vm.Pause(false);
 var cp=vm.Last;
 if(step<=8||step%10==0)Log($"Run {cp?.State} paused={vm.Paused} records={cp?.Total} balanced={cp?.Balanced} unknown={cp?.Unknown} gaps={cp?.Gaps} recovered={cp?.Recovered} dup={cp?.Duplicates} MB={Process.GetCurrentProcess().WorkingSet64/1048576}");
 if(time.Elapsed.TotalMinutes>(args.Contains("--fresh-control")?40:120)||File.Exists(Path.Combine(AppContext.BaseDirectory,"stop.test")))vm.Cancel();
 }
 var result=await task;
 Log($"Final {result?.State} count={result?.Total} balanced={result?.Balanced}");
 }catch(Exception ex){Log("Error "+ex.GetType().Name+" "+ex.HResult);}
 finally{window.Close();}
 }
}
#endif
