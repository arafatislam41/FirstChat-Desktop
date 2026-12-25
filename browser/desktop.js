import {MessengerAdapter} from './messenger/adapter.js'
import {FirstChatRunner} from './engine/runner.js'
import {readBatch} from './live/scan.js'
import {classifyMessageRecord} from './analytics/count-policy.js'
import {state} from './storage/storage-manager.js'

let observed, changes, sizes, last=0, removed=[], overflow=false
// Keep only adjacent IDs, never DOM objects or message bodies. A removal
// between observations is evidence to recheck, not a new counted row.
function trackMedia(node,add){
 if(node.nodeType!==1 || !sizes)return
 const track=el=>add?sizes.observe(el):sizes.unobserve(el)
 if(node.matches('img,video,audio'))track(node)
 for(const el of node.querySelectorAll('img,video,audio'))track(el)
}
function recordChanges(records){
 if(records.length)last=performance.now()
 for(const r of records){
   if(r.type==='childList'){
     for(const n of r.removedNodes)trackMedia(n,false)
     for(const n of r.addedNodes)trackMedia(n,true)
   }
   if(r.type!=='childList'||!r.removedNodes.length||r.target.closest?.('blockquote,[data-quoted-message],[data-message-id]'))continue
   const left=r.previousSibling?.dataset?.messageId, right=r.nextSibling?.dataset?.messageId
   if(!left||!right)continue
   for(const n of r.removedNodes){
     const id=n.dataset?.messageId
     if(!id||n.matches('[aria-hidden=true],[data-quoted-message],blockquote'))continue
     if(removed.length>=256){overflow=true;return}
     removed.push([left,id,right])
   }
 }
}
function watch(log) {
 if(observed===log)return
 if(changes)recordChanges(changes.takeRecords())
 changes?.disconnect()
 sizes?.disconnect()
 observed=log
 const mark=()=>{last=performance.now()}
 overflow=overflow||removed.length>0
 removed=[]
 changes=new MutationObserver(recordChanges)
 changes.observe(log,{subtree:true,childList:true,characterData:true,attributes:true,
   attributeFilter:['data-message-id','data-message-type','aria-busy','src','aria-label','href','data-call-type','data-voice-message','alt','data-sender','aria-hidden','hidden','data-is-self','download']})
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
 if(q.action==='settled'){
    if(observed!==log)return false
    recordChanges(changes.takeRecords())
    return performance.now()-last>=130
 }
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
 const gaps=[]
 const rows=readBatch(log,gaps).map(x=>{
    const c=classifyMessageRecord(x)
    const explicit=['photo','video','audio','voice','sticker','gif','file','link','post','reel','reply','forwarded','edited','attachment','audio-call','video-call','missed-call','reaction','system','unsent','deleted']
    const kind=!c.countable && c.eventKind!=='system'?c.eventKind:explicit.includes(x.type)?x.type:x.hint??(c.countable?c.kind==='text'&&/^[\p{Extended_Pictographic}\p{Emoji_Modifier}\u200d\ufe0f\s]+$/u.test(x.content)?'emoji':c.kind:c.eventKind)
    return {id:x.id,photoCount:x.photoCount,sender:x.sender,mine:x.sender==='You',time:x.timestamp?String(x.timestamp):null,kind,text:x.id&&!q.logText?null:x.content,media:x.media??x.type}
 })
 recordChanges(changes.takeRecords())
 const busy=callOverlay||gaps.length>0||!sample.noLoading||log.matches('[aria-busy=true]')
 const transient=busy?[]:removed.splice(0)
 const lost=overflow
 if(!busy)overflow=false
 return {route:here,rows,transient,lost,gaps,bottom:Math.abs(box.scrollTop-end)<3,top:Math.abs(box.scrollTop-top)<3,
 evidence:!!(sample.atBoundary&&sample.noLoading&&!sample.restricted&&sample.earliestTimestamp&&(sample.profileHeader||sample.introduction)),
 position:box.scrollTop,height:box.scrollHeight,callActive:callOverlay,busy,reverse}
}
