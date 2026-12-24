import {MessengerAdapter} from './messenger/adapter.js'
import {FirstChatRunner} from './engine/runner.js'
import {readBatch} from './live/scan.js'
import {classifyMessageRecord} from './analytics/count-policy.js'
import {state} from './storage/storage-manager.js'

let observed, changes, sizes, changed=0, last=0
function watch(log) {
 if(observed===log)return
 changes?.disconnect()
 sizes?.disconnect()
 observed=log
 const mark=()=>{changed++;last=performance.now()}
 changes=new MutationObserver(mark)
 changes.observe(log,{subtree:true,childList:true,characterData:true,attributes:true,
   attributeFilter:['data-message-id','data-message-type','aria-busy','src']})
 sizes=new ResizeObserver(mark)
 sizes.observe(log)
 for(const el of log.querySelectorAll('video,img,audio').values())sizes.observe(el)
 mark()
}
export function run(q){
 const here=location.href==="about:blank"?"https://fixture.invalid/t/test":location.href.split(/[?#]/)[0].replace(/\/$/,'')
 if(here!==q.thread)return null;
 const a=new MessengerAdapter()
 const log=a.transcript()
 if(!log)return null
 if(q.action==='settled')return observed===log && performance.now()-last>=130 && changes.takeRecords().length===0
 if(q.action==='check')return true
 if(q.action==='search'){
    const handle='__fc'+q.handle
    state.cursor=q.cursor
    const info={phase:'INITIALIZING',done:false,completed:0,total:0}
    const runner=new FirstChatRunner(a,q.options,u=>{
       if(u.state)info.phase=u.state
       if(Number.isInteger(u.completed))info.completed=u.completed
       if(u.total)info.total=u.total
    })
    globalThis[handle]=cmd=>{
       if(cmd==='stop'){runner.stop();delete globalThis[handle];return null}
       if(['retry','pause','resume'].includes(cmd))runner[cmd]()
       return {...info,cursor:state.cursor}
    }
    runner.run().then(x=>{info.done=true;info.phase=x.category}).catch(()=>{info.done=true;info.phase='ERROR'})
    return true
 }
 const box=a.messageScroller()
 if(!box)return null
 const reverse=getComputedStyle(box).flexDirection==='column-reverse'
 const range=Math.max(0,box.scrollHeight-box.clientHeight)
 const top=reverse?-range:0,end=reverse?0:range
 if(q.action!=='observe'){
   if(q.action==='restore'){
     if(!Number.isFinite(q.position)||!Number.isFinite(q.height)||q.height<=0||
        Math.abs(box.scrollHeight-q.height)>Math.min(box.clientHeight,q.height*.02)||
        log.matches('[aria-busy=true]'))return false
     box.scrollTop=Math.max(top,Math.min(end,q.position))
     return true
   }
   if(q.action==='latest')box.scrollTop=end
   if(q.action==='careful')box.scrollTop=Math.max(top,box.scrollTop-Math.max(1,box.clientHeight*.16))
   if(q.action==='older')box.scrollTop=Math.max(top,box.scrollTop-Math.max(1,box.clientHeight*(performance.now()-last<250?.32:.55)))
   if(q.action==='backtrack')box.scrollTop=Math.min(end,box.scrollTop+Math.max(1,box.clientHeight*.27))
   return true
 }
 watch(log)
 const sample=a.sampleHistory(box)
 const callOverlay=[...document.querySelectorAll('[role="dialog"],[role="alertdialog"]')].some(dialog=>
    dialog.getClientRects().length && !dialog.contains(log) &&
    (dialog.querySelector('[data-call-type]') || [dialog,...dialog.querySelectorAll('[aria-label]')].some(n=>
      /incoming call|answer call|decline call|end call|incoming (audio|video) call|কল ধরুন|কল শেষ|ইনকামিং কল/i.test(n.getAttribute('aria-label')||''))))
 const rows=readBatch(log).map(x=>{
    const c=classifyMessageRecord(x)
    const explicit=['photo','video','audio','voice','sticker','gif','file','link','post','reel','reply','forwarded','edited','attachment','audio-call','video-call','missed-call','reaction','system','unsent','deleted']
    const kind=!c.countable && c.eventKind!=='system'?c.eventKind:explicit.includes(x.type)?x.type:x.hint??(c.countable?c.kind==='text'&&/^[\p{Extended_Pictographic}\p{Emoji_Modifier}\u200d\ufe0f\s]+$/u.test(x.content)?'emoji':c.kind:c.eventKind)
    return {id:x.id,sender:x.sender,mine:x.sender==='You',time:x.timestamp?String(x.timestamp):null,kind,text:x.id&&!q.logText?null:x.content,media:x.media??x.type}
 })
 return {route:here,rows,bottom:Math.abs(box.scrollTop-end)<3,top:Math.abs(box.scrollTop-top)<3,
 evidence:!!(sample.atBoundary&&sample.noLoading&&!sample.restricted&&sample.earliestTimestamp&&(sample.profileHeader||sample.introduction)),
 position:box.scrollTop,height:box.scrollHeight,callActive:callOverlay,busy:callOverlay||!sample.noLoading||log.matches('[aria-busy=true]'),reverse}
}
