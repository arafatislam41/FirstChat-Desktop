namespace FirstChat;

// Exercises the packaged DOM reader in an isolated WebView, without a real account.
internal static class ReviewFixtures
{
    public static async Task Check(Browser host,Action<string> log)
    {
        int failures=0;
        void CheckCase(bool ok,string name)
        {
            log((ok?"PASS ":"FAIL ")+name);
            if(!ok) failures++;
        }
        async Task<Frame> Observe(string body)
        {
            await host.FixturePage(Diagnostics.Fixture(8));
            await host.View.ExecuteScriptAsync("(()=>{const r=log.querySelectorAll('[data-message-id]');"+body+"})()");
            return await host.ObserveAsync(Browser.Fixture,default);
        }
        var empty=await Observe("r[3].removeAttribute('aria-label');r[3].innerHTML='<span></span>';r[3].dataset.isSelf='true'");
        CheckCase(empty.Busy && empty.Gaps is [{Left:"m2",Id:"m3",Right:"m4"}] &&
            empty.Rows.All(x=>x.Id!="m3"),"empty bubble remains pending");
        var wrapper=await Observe("""
            const w=document.createElement('div');
            w.setAttribute('aria-label',r[3].getAttribute('aria-label'));
            r[3].removeAttribute('aria-label'); r[3].replaceWith(w); w.append(r[3]);
            """);
        CheckCase(wrapper.Rows.Length==8 && wrapper.Rows[3] is {Id:"m3",Sender:"Example",Time:not null},"label around keyed row");
        var hidden=await Observe("""
            r[3].setAttribute('aria-hidden','true');
            const c=r[2].cloneNode(true); c.style.display='none';r[3].after(c);
            """);
        CheckCase(hidden.Gaps is [{Left:"m2",Id:"m3",Right:"m4"}] && hidden.Rows.Length==7,"hidden row and hidden clone");
        var clone=await Observe("""
            r[3].style.display='none';
            const c=r[2].cloneNode(true); c.hidden=true;r[3].after(c);
            """);
        CheckCase(clone.Gaps is [{Left:"m2",Id:"m3",Right:"m4"}],"clone cannot become gap neighbour");
        var album=await Observe("""
            r[2].innerHTML='<a href="https://www.facebook.com/example">mention</a><img alt="Photo"><img alt="Photo">';
            r[3].innerHTML='<div data-quoted-message><a href="/reel/1">preview</a></div>answer';
            r[4].innerHTML='<a href="https://example.invalid/">caption</a><img alt="Photo">';
            """);
        CheckCase(album.Rows[2] is {Kind:"photo",PhotoCount:2} && album.Rows[3].Kind=="reply" &&
            album.Rows[4].Kind=="photo","album and photo caption links");
        var direct=await Observe("""
            log.style.cssText='display:flex;flex-direction:column-reverse';
            for(const el of Array.from(r).reverse()) log.append(el);
            """);
        var wrapped=await Observe("""
            log.style.cssText='display:flex;flex-direction:column-reverse';
            const w=document.createElement('div');log.append(w);w.append(...r);
            """);
        CheckCase(direct.Reverse && wrapped.Reverse && direct.Rows.Length==8 && wrapped.Rows.Length==8 &&
            direct.Rows.Select(x=>x.Id).SequenceEqual(Enumerable.Range(0,8).Select(i=>"m"+i)) &&
            direct.Rows.Select(x=>x.Id).SequenceEqual(wrapped.Rows.Select(x=>x.Id)),"direct and wrapped reverse layouts");
        var banner=await Observe("""
            const h=log.querySelector('header'); h.style.position='sticky';h.style.top='0'; h.querySelector('h3').textContent='Sample';
            """);
        var restricted=await Observe("log.querySelector('header').insertAdjacentHTML('afterend','<div>Enter PIN to restore</div>')");
        CheckCase(!banner.Evidence && !restricted.Evidence,"sticky and restore notices cannot prove start");
        await host.FixturePage(Diagnostics.Fixture(40));
        await host.View.ExecuteScriptAsync("""
            log.scrollTop=460;
            log.querySelectorAll('[data-message-id]')[12].innerHTML='<div role="alert">Enter your PIN to restore</div><blockquote>Sync now</blockquote>';
            log.insertAdjacentHTML('beforeend','<div role="note">Messages are end-to-end encrypted</div>');
            document.body.insertAdjacentHTML('beforeend','<aside><div role="alert">History unavailable</div></aside>');
            """);
        var safe=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(!safe.Top && !safe.Busy && safe.Block==HistoryBlock.None,"message and sidebar text never request restore");
        await host.View.ExecuteScriptAsync("""
            log.querySelectorAll('[data-message-id]')[11].insertAdjacentHTML('beforebegin','<div id="notice">Enter PIN to restore</div>');
            """);
        var restore=await host.ObserveAsync(Browser.Fixture,default);
        var moved=await host.Eval<bool>(Browser.Fixture,new {thread=Browser.Fixture,action="older"},default);
        CheckCase(restore.Block==HistoryBlock.Restore && restore.Busy && !restore.Evidence && !moved &&
            await host.View.ExecuteScriptAsync("log.scrollTop===460")=="true","mid-scroll restore blocks movement");
        await host.View.ExecuteScriptAsync("notice.textContent='Syncing messages…'");
        CheckCase((await host.ObserveAsync(Browser.Fixture,default)).Block==HistoryBlock.Syncing,"sync while away from top");
        await host.View.ExecuteScriptAsync("notice.textContent='You are offline'");
        CheckCase((await host.ObserveAsync(Browser.Fixture,default)).Block==HistoryBlock.Offline,"offline warning in transcript");
        await host.View.ExecuteScriptAsync("notice.remove();log.style.display='none';document.body.insertAdjacentHTML('afterbegin','<div role=dialog id=gate>বার্তা পুনরুদ্ধার করতে পিন দিন</div>')");
        try
        {
            var dialog=await host.ObserveAsync(Browser.Fixture,default);
            CheckCase(dialog.Block==HistoryBlock.Restore && dialog.Rows.Length==0,"Bengali restore dialog without transcript");
        }
        catch(CoverageException) { CheckCase(false,"Bengali restore dialog without transcript"); }
        await host.View.ExecuteScriptAsync("log.style.display='';gate.textContent='Log in to Messenger'");
        CheckCase((await host.ObserveAsync(Browser.Fixture,default)).Block==HistoryBlock.Login,"login dialog");
        await host.View.ExecuteScriptAsync("gate.remove()");
        var back=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(!back.Busy && back.Rows.Length==40 && !back.Lost,"resume observation after notice clears");
        var normal=await Observe("""
            log.insertAdjacentHTML('beforeend','<div role=note>Messages are end-to-end encrypted.</div><div hidden role=progressbar></div>');
            r[2].insertAdjacentHTML('beforeend','<blockquote><div role=progressbar>Sync now</div></blockquote>');
            """);
        CheckCase(normal.Block==HistoryBlock.None && !normal.Busy && normal.Rows.Length==8 &&
            await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.None,"ordinary encryption notice and quoted progress");
        await host.View.ExecuteScriptAsync("document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Enter your PIN to restore</div>')");
        CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Restore,"prompt between read and commit");
        await host.FixturePage(Diagnostics.Fixture(8));
        CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Changed,"same route reload invalidates previous observation");
        await host.ObserveAsync(Browser.Fixture,default);
        await host.View.ExecuteScriptAsync("log.querySelector('[data-message-id]').dataset.messageId='other'");
        CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Changed,"row replacement before commit");
        await host.ObserveAsync(Browser.Fixture,default);
        await host.View.ExecuteScriptAsync("""
            (()=>{const n=log.querySelector('[data-message-id]');n.setAttribute('aria-label',n.getAttribute('aria-label').replace('by You','by Example'))})()
            """);
        CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Recheck,"accessible sender change before commit");
        await host.ObserveAsync(Browser.Fixture,default);
        await host.View.ExecuteScriptAsync("log.querySelector('[data-message-id]').append(document.createElement('audio'))");
        CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Recheck,"media added before commit");
        await host.View.ExecuteScriptAsync("log.style.display='none';document.querySelector('main').insertAdjacentHTML('afterbegin','<div role=progressbar>Loading…</div>')");
        var loading=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(loading.Block==HistoryBlock.Loading && loading.Busy && loading.Rows.Length==0,"cold start before transcript mounts");
        await host.FixturePage(Diagnostics.Fixture(8));
        using(var db=new Store(Path.Combine(Paths.Root,"delayed-edge.db")))
        {
            bool scheduled=false,inserted=false;
            var control=new ScanControl { Delay=async (_,ct)=>{
                ct.ThrowIfCancellationRequested();
                if(!scheduled || inserted) return;
                inserted=true;
                await host.View.ExecuteScriptAsync("""
                    (()=>{const first=log.querySelector('[data-message-id]'),older=first.cloneNode(true);
                    older.dataset.messageId='m-1';first.before(older)})()
                    """);
            }};
            var result=await new Counter(host,db,control,p=>{
                if(p.Detail=="Rechecking the oldest loaded messages.") scheduled=true;
            }).Run(Checkpoint.New(Browser.Fixture),false,default);
            CheckCase(inserted && result.State=="COMPLETED" && result.Total==9 && result.Duplicates==0 &&
                db.Has(result.Id,"I"+Token.Hash("m-1")) && db.MatchesTotals(result),"late prepend during final edge recheck");
        }
        await Observe("""
            for(const el of r){const w=document.createElement('article');el.replaceWith(w);w.append(el)}
            """);
        await host.View.ExecuteScriptAsync("""
            (()=>{const w=document.createElement('article');w.innerHTML='<div data-message-id="temporary">row</div>';
            log.querySelectorAll('article')[3].before(w);w.remove()})()
            """);
        var removed=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(removed.Transient?.Any(t=>t.SequenceEqual(new[]{"m2","temporary","m3"}))==true,"wrapper removal evidence");
        await host.View.ExecuteScriptAsync("log.querySelectorAll('[data-message-id]')[3].dataset.messageId='replacement'");
        var replaced=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(replaced.Transient is [{ Length:3 }] && replaced.Transient[0].SequenceEqual(new[]{"m2","m3","m4"}),
            "replacement inside article retains original neighbours");
        var reply=await Observe("""
            const quote='<div data-quoted-message aria-label="Message sent January 1, 2020, 9:00 AM by Bob: Old"><time datetime="2020-01-01T09:00:00Z"></time>Old</div>';
            for(const n of [r[2],r[3],r[4]])n.removeAttribute('aria-label');
            r[2].innerHTML=quote+'Reply';
            r[3].innerHTML=quote.replace('data-quoted-message','aria-hidden="true"')+'Answer';
            r[4].innerHTML='<blockquote>'+quote+'</blockquote><span aria-label="Message sent January 1, 2025, 10:00 AM by You: Reply"><time datetime="2025-01-01T10:00:00Z"></time>Reply</span>';
            """);
        CheckCase(reply.Rows[2] is {Sender:null,Mine:false,Time:null} && reply.Rows[3] is {Sender:null,Mine:false,Time:null},
            "quoted and hidden metadata leave missing author and date unknown");
        CheckCase(reply.Rows[4] is {Mine:true,Time:1735725600000L},"reply uses its own author and timestamp");
        await Observe("""
            window.liveObservers=0;
            for(const name of ['MutationObserver','ResizeObserver']){
              window[name]=class extends window[name]{
                observe(...args){if(!this.tracked){window.liveObservers++;this.tracked=true}super.observe(...args)}
                disconnect(){if(this.tracked){window.liveObservers--;this.tracked=false}super.disconnect()}
              }
            }
            """);
        await host.View.ExecuteScriptAsync("""
            document.body.insertAdjacentHTML('beforeend','<div role="dialog" aria-label="Incoming call" id="overlay">Call</div>');
            log.querySelectorAll('[data-message-id]')[3].dataset.messageId='replacement'
            """);
        var call=await host.ObserveAsync(Browser.Fixture,default);
        await host.View.ExecuteScriptAsync("overlay.remove()");
        var recycled=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(call.CallActive && !call.Lost && call.Transient is {Length:0} &&
            recycled.Transient?.Any(t=>t.SequenceEqual(new[]{"m2","m3","m4"}))==true,"ID recycling during a call");
        await host.View.ExecuteScriptAsync("log.style.display='none'");
        int unavailable=0;
        for(int i=0;i<3;i++)
        {
            try { await host.ObserveAsync(Browser.Fixture,default); }
            catch(CoverageException) { unavailable++; }
        }
        var disconnected=await host.View.ExecuteScriptAsync("window.liveObservers");
        await host.View.ExecuteScriptAsync("log.style.display=''");
        var resumed=await host.ObserveAsync(Browser.Fixture,default);
        var active=await host.View.ExecuteScriptAsync("window.liveObservers");
        CheckCase(unavailable==3 && disconnected=="0" && active=="2" &&
            !resumed.Lost && resumed.Transient is {Length:0},"missing transcript detaches observers and recovers once");
        await host.FixturePage(Diagnostics.Fixture(30));
        await host.ObserveAsync(Browser.Fixture,default);
        await Task.Delay(250);
        await host.MoveAsync(Browser.Fixture,"latest",default);
        CheckCase(!await host.Eval<bool>(Browser.Fixture,new {thread=Browser.Fixture,action="settled"},default),
            "motion restarts quiet period");
        foreach(var (name,change) in new (string,string)[]{
            ("voice button","n.insertAdjacentHTML('beforeend','<button aria-label=\"Play voice message\"></button>')"),
            ("call card","n.insertAdjacentHTML('beforeend','<div data-call-type=video></div>')"),
            ("late accessible label","n.lastChild.setAttribute('aria-label','Missed audio call')"),
            ("duration","n.dataset.callDuration='12'"),
            ("forwarded","n.dataset.forwarded='true'"),
            ("edited","n.dataset.edited='true'"),
            ("hidden row","n.style.display='none'"),
            ("class visibility","n.className='test-hidden'"),
            ("URL text","n.firstChild.data='https://example.invalid/reel/1'"),
            ("quote wrapper","n.insertAdjacentHTML('beforeend','<blockquote>quoted</blockquote>')")})
        {
            await Observe("document.head.insertAdjacentHTML('beforeend','<style>.test-hidden{display:none}</style>');r[3].append(document.createElement('button'))");
            await host.View.ExecuteScriptAsync("(()=>{const n=log.querySelectorAll('[data-message-id]')[3];"+change+"})()");
            CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Recheck,name+" invalidates old read");
        }
        var sibling=await Observe("""
            log.insertAdjacentHTML('afterbegin','<div role=row><span aria-label="Message sent Jan 1, 2025, 10:00 AM by Sample"></span><div><p>Enter your PIN to restore your chat</p></div></div>');
            """);
        CheckCase(sibling.Block==HistoryBlock.None,"sibling-labelled row cannot request PIN");
        var outside=await Observe("""
            document.body.append(log);
            document.body.insertAdjacentHTML('afterbegin','<div role=alert>Log in to Messenger</div>');
            """);
        CheckCase(outside.Block==HistoryBlock.None,"unscoped banner outside transcript");
        var hiddenControls=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Settings<button hidden aria-label="Answer call"></button><div aria-hidden=true>Enter your PIN</div><blockquote><button data-call-type=video>Call</button></blockquote></div>');
            """);
        CheckCase(hiddenControls.Block==HistoryBlock.None,"hidden or quoted controls in dialog");
        var visibleRecovery=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Restore your messages<textarea></textarea><input type=password></div>');
            """);
        CheckCase(visibleRecovery.Block==HistoryBlock.Restore,"notice near form fields");
        var complexNotice=await Observe("""
            log.insertAdjacentHTML('afterbegin','<div><span>Enter</span> <span>your</span> <span>PIN</span> <span>to</span> <span>restore</span> <span>messages</span></div>');
            """);
        CheckCase(complexNotice.Block==HistoryBlock.Restore,"multi-part notice in transcript");
        var quietDialog=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Settings<button style="display:none" aria-label="Answer call"></button><span aria-hidden=true>Restore your chat</span><textarea>Enter your PIN</textarea></div>');
            """);
        CheckCase(quietDialog.Block==HistoryBlock.None,"hidden call button and form contents ignored");
        await host.View.ExecuteScriptAsync("""
            document.querySelector('[role=dialog]').remove();
            log.replaceWith(log.cloneNode(true));
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog aria-label="Incoming call">Call</div>');
            """);
        var swapping=await host.ObserveAsync(Browser.Fixture,default);
        await host.View.ExecuteScriptAsync("""
            document.querySelectorAll('[role=log] [data-message-id]')[3].dataset.messageId='new';
            document.querySelector('[role=dialog]').remove();
            """);
        var afterCall=await host.ObserveAsync(Browser.Fixture,default);
        CheckCase(swapping.CallActive && afterCall.Transient?.Any(t=>t.SequenceEqual(new[]{"m2","m3","m4"}))==true,
            "watch replaced transcript during call");
        await Observe("r[3].setAttribute('aria-hidden','true')");
        await host.View.ExecuteScriptAsync("log.querySelectorAll('[data-message-id]')[3].dataset.messageId='hiddenReplacement'");
        CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Changed,"hidden placeholder changed before commit");
        foreach(var (name,js) in new (string,string)[]{
            ("text","h.firstChild.data='Loading earlier messages'"),
            ("sticky","h.parentElement.style.position='sticky'"),
            ("removal","h.parentElement.remove()")})
        {
            var intro=await Observe("log.querySelector('header').innerHTML='<h3>Conversation began</h3>'");
            await host.View.ExecuteScriptAsync("(()=>{const h=log.querySelector('h3');"+js+"})()");
            CheckCase(intro.Evidence && await host.CheckHistoryAsync(Browser.Fixture,default)!=HistoryBlock.None,
                "intro "+name+" requires new evidence");
        }
        var longPrompt=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog><p>'+'Encryption information. '.repeat(32)+'<button>Enter your PIN to restore messages</button></p></div>');
            """);
        CheckCase(longPrompt.Block==HistoryBlock.Restore,"prompt after long introduction");
        var labelled=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog><button aria-label="Sync now">Continue</button></div>');
            """);
        CheckCase(labelled.Block==HistoryBlock.Restore,"visible action label in dialog");
        var hiddenNote=await Observe("""
            log.insertAdjacentHTML('afterbegin','<div><span aria-hidden=true>Enter your PIN to restore</span>Ordinary note</div>');
            """);
        CheckCase(hiddenNote.Block==HistoryBlock.None && hiddenNote.Evidence,"hidden notice text cannot suppress valid top");
        var gridPrompt=await Observe("""
            log.setAttribute('role','grid');
            log.insertAdjacentHTML('afterbegin','<div role=row><div role=alert>Restore your messages</div></div>');
            """);
        CheckCase(gridPrompt.Block==HistoryBlock.Restore,"grid system row with recovery alert");
        var gridText=await Observe("""
            log.setAttribute('role','grid');
            log.insertAdjacentHTML('afterbegin','<div role=row><span aria-label="Message sent January 1, 2025, 10:00 AM by Example"></span><div role=alert>Enter your PIN</div></div>');
            """);
        CheckCase(gridText.Block==HistoryBlock.None,"grid message row cannot request PIN");
        var invisible=await Observe("""
            log.querySelector('header').innerHTML='<h3><span aria-hidden=true>Conversation began</span>Ordinary title</h3>';
            """);
        CheckCase(!invisible.Evidence,"hidden introduction provides no proof");
        var dated=await Observe("""
            log.setAttribute('role','grid');
            log.insertAdjacentHTML('afterbegin','<div role=row><time datetime="2025-01-01">January</time><div role=alert>Enter your PIN to restore your messages</div></div>');
            """);
        CheckCase(dated.Block==HistoryBlock.Restore && !dated.Evidence,"timestamp beside a grid restore notice");
        var datedChat=await Observe("""
            log.setAttribute('role','grid');
            log.insertAdjacentHTML('afterbegin','<div role=row><time datetime="2025-01-01">January</time><div>Enter your PIN to restore your messages</div></div>');
            """);
        CheckCase(datedChat.Block==HistoryBlock.None,"unlabelled dated row is not a system action");
        var roleButton=await Observe("""
            log.insertAdjacentHTML('afterbegin','<div><span role=button aria-label="Restore your messages">Continue</span></div>');
            """);
        CheckCase(roleButton.Block==HistoryBlock.Restore,"role button accessible name in log");
        var icons=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog><div style="height:24px;overflow:hidden">'+'Information '.repeat(260)+'</div>'+'<span aria-label="Icon">•</span>'.repeat(40)+'<button aria-label="Sync now">OK</button></div>');
            """);
        CheckCase(icons.Block==HistoryBlock.Restore,"dialog actions have priority over decorative labels");
        var offscreen=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog style="height:110px;overflow:auto"><div style="height:3000px">Details</div><button><span>Enter your PIN to restore</span></button></div>');
            """);
        CheckCase(offscreen.Block==HistoryBlock.Restore,"action below the fold in a scrollable dialog");
        var hiddenAction=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog style="height:110px;overflow:auto">Details<button hidden>Sync now</button><button aria-hidden=true>Enter PIN</button><blockquote><button>Restore your messages</button></blockquote><button style="visibility:hidden">Enter PIN</button></div>');
            """);
        CheckCase(hiddenAction.Block==HistoryBlock.None,"hidden and quoted dialog actions stay excluded");
        var blank=await Observe("""
            log.querySelector('header').innerHTML='<img width=40 height=40 alt="Sample"><h3 style="min-height:16px"><span aria-hidden=true>Hidden</span></h3>';
            """);
        CheckCase(!blank.Evidence,"empty profile heading cannot establish start");
        var avatar=await Observe("""
            log.querySelector('header').innerHTML='<img width=40 height=40 alt="Sample"><h3>Sample</h3>';
            """);
        await host.View.ExecuteScriptAsync("document.styleSheets[0].insertRule('header img{display:none}',0)");
        CheckCase(avatar.Evidence && await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Recheck,
            "layout-only loss of profile evidence requires a fresh read");
        var unkeyed=await Observe("r[3].removeAttribute('data-message-id')");
        CheckCase(unkeyed.Rows.Any(row=>!row.Stable) && unkeyed.Rows.All(row=>row.Text==null),
            "unkeyed rows stay private across the bridge");
        foreach(var (body,expected,name) in new (string,HistoryBlock,string)[]{
            ("<p>Enter your PIN to restore your messages</p><button>Continue</button>",HistoryBlock.Restore,"restore paragraph"),
            ("<p>Log in to Messenger</p>",HistoryBlock.Login,"login paragraph"),
            ("<button aria-label='Answer call'>Answer</button>",HistoryBlock.Call,"incoming call"),
            ("<button data-call-type='video'>Call</button>",HistoryBlock.Call,"video call"),
            ("<p>মেসেজ পুনরুদ্ধার</p>",HistoryBlock.Restore,"Bengali restore"),
            ("<div style='opacity:0'><button aria-label='Answer call'>Answer</button></div>",HistoryBlock.None,"transparent call"),
            ("<div style='overflow:hidden;height:0'><button>Sync now</button></div>",HistoryBlock.None,"collapsed restore")
        })
        {
            var sample=await Observe($$"""
                document.body.insertAdjacentHTML('afterbegin',`<div role="dialog" style="height:110px;overflow:auto"><div style="height:3000px">Details</div>{{body}}</div>`);
                """);
            CheckCase(sample.Block==expected,"scrollable dialog "+name);
        }
        foreach(var (body,expected) in new (string,HistoryBlock)[]{
            ("<button>Enter your PIN to restore</button>",HistoryBlock.Restore),
            ("<span role='button' aria-label='Restore your messages'>Continue</span>",HistoryBlock.Restore),
            ("<span>Restore your messages</span>",HistoryBlock.None),
            ("<blockquote><button>Enter your PIN</button></blockquote>",HistoryBlock.None),
            ("<div data-message-id='chat'><button>Sync now</button></div>",HistoryBlock.None)
        })
        {
            var grid=await Observe($$"""
                log.setAttribute('role','grid');
                log.insertAdjacentHTML('afterbegin',`<div role=row><time datetime="2025-01-01">Jan 1</time><div role=gridcell>{{body}}</div></div>`);
                """);
            CheckCase(grid.Block==expected && (expected==HistoryBlock.None || !grid.Evidence),"timestamped grid control "+body);
        }
        foreach(var style in new[]{"opacity:0","height:0;overflow:hidden","width:0;overflow:clip","visibility:hidden"})
        {
            var suppressed=await Observe($$"""
                document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Details<div style="{{style}}"><button>Sync now</button></div></div>');
                """);
            CheckCase(suppressed.Block==HistoryBlock.None,"invisible dialog subtree "+style);
        }
        var transparent=await Observe("""
            document.body.insertAdjacentHTML('afterbegin','<div role=dialog>Options<button style="opacity:0">Sync now</button></div>');
            """);
        CheckCase(transparent.Block==HistoryBlock.None,"transparent dialog button");
        foreach(string style in new[]{"display:none","visibility:hidden","opacity:0"})
        {
            var layoutRows=await Observe("");
            await host.View.ExecuteScriptAsync("document.styleSheets[0].insertRule('[data-message-id=m3]{"+style+"}',0)");
            CheckCase(layoutRows.Rows.Length==8 && await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Recheck,
                "layout-only loss of a mounted message requires a new read "+style);
            var afterStyle=await host.ObserveAsync(Browser.Fixture,default);
            CheckCase(afterStyle.Gaps is [{Id:"m3"}] && afterStyle.Busy,"layout-hidden row becomes pending "+style);
            await host.View.ExecuteScriptAsync("document.styleSheets[0].deleteRule(0)");
            CheckCase(await host.CheckHistoryAsync(Browser.Fixture,default)==HistoryBlock.Recheck,
                "layout-only return of a hidden row requires a new read "+style);
        }
        var overlay=await Observe("log.querySelector('header').style.position='absolute'");
        CheckCase(!overlay.Evidence,"floating profile overlay cannot prove start");
        foreach(var (body,expected) in new (string,HistoryBlock)[]{
            ("<p>Enter your PIN to restore messages</p>",HistoryBlock.Restore),
            ("<button aria-label='Answer call'>Answer</button>",HistoryBlock.Call),
            ("<div style='opacity:0'><button>Sync now</button></div>",HistoryBlock.None),
            ("<div style='height:0;overflow:hidden'><button>Sync now</button></div>",HistoryBlock.None)
        })
        {
            var modal=await Observe($$"""
                document.body.insertAdjacentHTML('afterbegin',`<div role="dialog" style="overflow:hidden;border-radius:10px">
                  <div style="height:100px;overflow-y:auto"><div style="height:2000px">Details</div>{{body}}</div></div>`);
                """);
            CheckCase(modal.Block==expected,"clipped scrollable modal "+body);
        }
        foreach(string style in new[]{"visibility:hidden","opacity:0","height:0;overflow:hidden"})
        {
            var dormant=await Observe($$"""
                r[3].insertAdjacentHTML('beforebegin','<div style="{{style}}"><div role="progressbar">Loading</div></div>');
                """);
            CheckCase(!dormant.Busy && !(dormant.Gaps?.Length>0) && dormant.Rows.Length==8,
                "inactive progress indicator "+style);
        }
        var loadingPair=await Observe("""
            r[4].style.display='none';
            r[4].insertAdjacentHTML('beforebegin','<div role="progressbar">Loading</div>');
            """);
        CheckCase(loadingPair.Busy && loadingPair.Gaps?.Any(g=>g is {Left:"m3",Id:null,Right:"m4"})==true &&
            loadingPair.Gaps.Any(g=>g is {Left:"m3",Id:"m4",Right:"m5"}),"anonymous and keyed arrival neighbours");
        var deep=await Observe("""
            let root=log;
            for(let i=0;i<25;i++) root=root.appendChild(document.createElement('div'));
            root.style='position:absolute;top:1px;left:1px';
            root.innerHTML='<div style="height:1px"><span>a</span><span>b</span></div>'.repeat(200);
            window.__styleReads=0;
            const style=window.getComputedStyle;
            window.getComputedStyle=(...args)=>{window.__styleReads++;return style.apply(window,args)};
            """);
        int reads=int.Parse(await host.View.ExecuteScriptAsync("window.__styleReads"));
        await host.View.ExecuteScriptAsync("window.__styleReads=0");
        var guard=await host.CheckHistoryAsync(Browser.Fixture,default);
        int checks=int.Parse(await host.View.ExecuteScriptAsync("window.__styleReads"));
        log($"Synthetic deep tree style reads observe={reads}, guard={checks}");
        CheckCase(deep.Rows.Length==8 && deep.Block==HistoryBlock.None && guard==HistoryBlock.None &&
            reads is >0 and <3000 && checks is >0 and <3000,"bounded style lookups per deep notice sample");
        await CheckGuardReread(host,CheckCase);
        await CheckAdjacentSlots(host,CheckCase);
        await CheckScrollingResume(host,CheckCase);
        if(failures>0) throw new Exception($"DOM review failures {failures}");
    }

    sealed class DuringSave(Browser browser) : IConversationAdapter,IHistoryGuard
    {
        public int Checks,Reads;
        public HistoryBlock First;
        public Task<Frame> ObserveAsync(string thread,CancellationToken ct)
        {
            Reads++;
            return browser.ObserveAsync(thread,ct);
        }
        public Task MoveAsync(string thread,string action,CancellationToken ct)=>browser.MoveAsync(thread,action,ct);
        public async Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct)
        {
            if(++Checks==1)
            {
                await browser.View.ExecuteScriptAsync("log.querySelector('[data-message-id]').classList.add('hovered')");
                return First=await browser.CheckHistoryAsync(thread,ct);
            }
            return await browser.CheckHistoryAsync(thread,ct);
        }
    }

    static async Task CheckGuardReread(Browser host,Action<bool,string> check)
    {
        await host.FixturePage(Diagnostics.Fixture(8));
        using var db=new Store(Path.Combine(Paths.Root,"visual-change.db"));
        var feed=new DuringSave(host);
        var result=await new Counter(feed,db,new ScanControl {Delay=(_,_)=>Task.CompletedTask},_=>{})
            .Run(Checkpoint.New(Browser.Fixture),false,default);
        check(feed.First==HistoryBlock.Recheck && feed.Checks==3 && feed.Reads>=12 &&
            result.State=="COMPLETED" && result.Total==8 && result.Duplicates==0 &&
            db.MatchesTotals(result),"hover during commit triggers fresh read and completes");
    }

    static async Task CheckAdjacentSlots(Browser host,Action<bool,string> check)
    {
        await host.FixturePage(Diagnostics.Fixture(8));
        var full=(await host.ObserveAsync(Browser.Fixture,default)).Rows;
        var path=Path.Combine(Paths.Root,"adjacent-slots.db");
        var control=new ScanControl {Delay=(_,_)=>Task.CompletedTask};
        string session;
        using(var db=new Store(path))
        {
            var saved=db.Commit(Checkpoint.New(Browser.Fixture) with {State="STALLED"},
                [..full[..3],..full[5..]],full[..3].Select(x=>x.Key).ToArray(),latest:full[5..].Select(x=>x.Key).ToArray());
            session=saved.Id;
            await host.View.ExecuteScriptAsync("for(const i of [3,4])log.querySelectorAll('[data-message-id]')[i].style.display='none'");
            using var stop=new CancellationTokenSource();
            var held=await new Counter(host,db,control,p=>{
                if(p.Session.History?.Retries>0) stop.Cancel();
            }).Run(saved,false,stop.Token);
            check(held.State=="CANCELLED" && held.Total==6 && held.Rendering?.Length==2,
                "adjacent hidden slots saved before cancellation");
        }
        using var reopened=new Store(path);
        await host.View.ExecuteScriptAsync("for(const i of [4,3])log.querySelectorAll('[data-message-id]')[i].remove()");
        var restart=reopened.Read(session)!;
        var blocked=await new Counter(host,reopened,control,_=>{}).Run(restart,false,default);
        var still=reopened.Read(session)!;
        check(blocked.State=="STALLED" && still.Total==6 && still.Rendering!=null &&
            restart.Rendering is {Length:2} && restart.Rendering.All(still.Rendering.Contains) &&
            still.Rendering.Select(g=>g.Id).ToHashSet().SetEquals([full[3].Key,full[4].Key]) &&
            !reopened.Has(session,full[3].Key) && !reopened.Has(session,full[4].Key),
            $"reopening without either hidden ID preserves original count ({blocked.State}, total {still.Total}, constraints {still.Rendering?.Length})");
        await host.FixturePage(Diagnostics.Fixture(8));
        var done=await new Counter(host,reopened,control,_=>{}).Run(reopened.Read(session)!,false,default);
        check(done.State=="COMPLETED" && done.Total==8 && done.Awaiting==0 && done.Recovered==2 &&
            done.Duplicates==0 && reopened.AllKnown(session,full.Select(x=>x.Key).ToArray()),
            "both delayed IDs recovered once after reopening");
    }

    // Use the real browser adapter, including scrollTop, header evidence
    // and guard. Only a slice of the synthetic conversation is mounted.
    static async Task CheckScrollingResume(Browser host,Action<bool,string> check)
    {
        await host.FixturePage(Diagnostics.Fixture(48));
        var original=(await host.ObserveAsync(Browser.Fixture,default)).Rows;
        using var db=new Store(Path.Combine(Paths.Root,"scrolling-resume.db"));
        var saved=db.Commit(Checkpoint.New(Browser.Fixture) with {State="STALLED"},
            original.Where((_,i)=>i!=19).ToArray(),original[..4].Select(r=>r.Key).ToArray(),
            latest:original[^4..].Select(r=>r.Key).ToArray());
        await host.View.ExecuteScriptAsync("""
            (()=>{
              const all=Array.from(log.querySelectorAll('[data-message-id]'));
              const header=log.querySelector('header'), height=48;
              log.style.overflowAnchor='none';
              log.scrollTop=log.scrollHeight;
              let previous=-1,changes=0;
              const spacer=n=>{const el=document.createElement('div');el.style.height=n*height+'px';return el};
              window.mount=()=>{
                const first=Math.min(32,Math.max(0,Math.floor((log.scrollTop-header.offsetHeight)/height)-2));
                if(first===previous)return changes;
                previous=first;
                const scroll=log.scrollTop;
                log.replaceChildren(header,spacer(first),...all.slice(first,first+16),spacer(32-first));
                log.scrollTop=scroll;
                return ++changes;
              };
              window.mount();
            })()
            """);
        var initial=await host.ObserveAsync(Browser.Fixture,default);
        using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(25));
        var control=new ScanControl{Delay=async (ms,ct)=>{
            ct.ThrowIfCancellationRequested();
            if(ms>0) await host.View.ExecuteScriptAsync("window.mount()");
        }};
        var cp=await new Counter(host,db,control,_=>{}).Run(saved,false,timeout.Token);
        var end=await host.ObserveAsync(Browser.Fixture,default);
        int.TryParse(await host.View.ExecuteScriptAsync("window.mount()"),out int windows);
        check(initial.Bottom && !initial.Top && initial.Rows.Length==16 && windows>=3 &&
            end.Top && end.Evidence && end.Rows.Length==16 && cp.State=="COMPLETED" &&
            cp.Total==48 && cp.Mine==24 && cp.Other==24 && cp.Recovered==1 && cp.Duplicates==0 &&
            db.MatchesTotals(cp) && db.AllKnown(cp.Id,original.Select(r=>r.Key).ToArray()),
            $"WebView2 saved-range resume across {windows} mounted windows, {cp.Total}/48, {cp.State}");
    }
}
