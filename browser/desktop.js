import {MessengerAdapter} from './messenger/adapter.js'
import {FirstChatRunner} from './engine/runner.js'
import {readBatch,rowHasLayout} from './live/scan.js'
import {classifyMessageRecord} from './analytics/count-policy.js'
import {state} from './storage/storage-manager.js'

let observed, changes, sizes, last=0, lastMove=0, removed=[], overflow=false
let changedSinceRead=true
let identityChanged=false
let observedStart=false
let observedLayout=[]
const a=new MessengerAdapter()
function startEvidence(sample){
  return !!(sample.atBoundary && sample.noLoading && !sample.restricted &&
    sample.earliestTimestamp && (sample.profileHeader || sample.introduction))
}
const excluded='[aria-hidden=true],blockquote,[data-quoted-message]'
function messageNodes(node){
 return [...node.querySelectorAll('[data-message-id]')].filter(n=>!n.closest(excluded))
}
function adjacentId(node,backwards){
 while(node && node.nodeType!==1) node=backwards?node.previousSibling:node.nextSibling
 if(!node || node.closest(excluded))return null
 if(node.dataset.messageId)return node.dataset.messageId
 const ids=messageNodes(node)
 return ids.length===1?ids[0].dataset.messageId:null
}
function rememberReplacement(target,oldId){
 // The keyed bubble may be nested inside a row. Climb only wrappers
 // belonging to this one bubble, never a group of separate messages.
 if(!oldId || !observed?.contains(target) || target.parentElement?.closest('[data-message-id]'))return
 let row=target
 while(row.parentElement){
   const parent=row.parentElement
   const left=adjacentId(row.previousSibling,true), right=adjacentId(row.nextSibling,false)
   if(left && right){remember(left,oldId,right,parent);return}
   if(left || right || parent===observed || messageNodes(parent).some(n=>n!==target))return
   row=parent
 }
}
function remember(left,id,right,parent){
 if(!left||!right||!id||id===left||id===right||left===right)return
 if(removed.length>=256)overflow=true
 else if(parent && getComputedStyle(parent).flexDirection==='column-reverse')removed.push([right,id,left])
 else removed.push([left,id,right])
}
// Keep only adjacent IDs, never DOM objects or message bodies. A removal
// between observations is evidence to recheck, not a new counted row.
function trackMedia(node,add){
 if(node.nodeType!==1 || !sizes)return
 const track=el=>add?sizes.observe(el):sizes.unobserve(el)
 if(node.matches('img,video,audio'))track(node)
 for(const el of node.querySelectorAll('img,video,audio'))track(el)
}
const identityAttrs=new Set(['data-message-id','data-message-type','data-is-self','data-sender',
 'data-call-type','data-voice-message','data-quoted-message','data-call-duration','data-forwarded',
 'data-edited','hidden','aria-hidden','aria-busy','role'])
const rowRoot='[data-message-id],[role=row],[aria-label*="Message sent"],[aria-label*="মেসেজ পাঠানো"],time[datetime],header,[role=banner],[role=heading],h2,h3,[role=note]'
const rowEvidence=rowRoot+',[data-call-type],[data-voice-message],[data-call-duration],[data-forwarded],[data-edited],blockquote,[data-quoted-message],[role=progressbar],[aria-busy=true],img,video,audio,a[href]'
function affectsCount(r){
 if(r.type==='characterData')return !!r.target.parentElement?.closest(rowRoot)
 const inRow=!!r.target.closest(rowRoot)
 if(r.type==='attributes'){
   const attr=r.attributeName
   if(r.oldValue===r.target.getAttribute(attr))return false
   if(identityAttrs.has(attr))return true
   if(inRow)return true
   if(attr==='aria-label')return r.target.matches(rowEvidence) || /Message sent|মেসেজ পাঠানো/.test(r.oldValue||'')
   return (attr==='style'||attr==='class') && !!r.target.querySelector(rowEvidence)
 }
 return r.type==='childList' && (inRow || [...r.addedNodes,...r.removedNodes].some(n=>
   n.nodeType===1 && (n.matches(rowEvidence) || n.querySelector(rowEvidence))))
}
function recordChanges(records){
 if(records.length)last=performance.now()
 for(const r of records){
   if(r.type==='childList'){
     for(const n of r.removedNodes)trackMedia(n,false)
     for(const n of r.addedNodes)trackMedia(n,true)
   }
   if(r.target.closest?.('blockquote,[data-quoted-message]') && r.attributeName!=='data-quoted-message')continue
   if(affectsCount(r))changedSinceRead=true
   if(r.type==='attributes'&&r.attributeName==='data-message-id'&&r.oldValue!==r.target.dataset.messageId){
     identityChanged=true
     rememberReplacement(r.target,r.oldValue)
   }
   if(r.type!=='childList'||!r.removedNodes.length||r.target.closest?.('[data-message-id]'))continue
   const left=adjacentId(r.previousSibling,true), right=adjacentId(r.nextSibling,false)
   if(!left||!right)continue
   for(const n of r.removedNodes){
     if(n.nodeType!==1)continue
     for(const el of n.dataset.messageId?[n]:n.querySelectorAll('[data-message-id]')){
       if(!el.closest('[aria-hidden=true],[data-quoted-message],blockquote'))remember(left,el.dataset.messageId,right,r.target)
     }
   }
 }
}
function detach(){
 if(changes)recordChanges(changes.takeRecords())
 changes?.disconnect()
 sizes?.disconnect()
 changes=sizes=observed=a.scroller=null
 observedLayout=[]
 changedSinceRead=true
 // A disappearing transcript must not silently discard removal evidence.
 overflow=overflow||removed.length>0
 removed=[]
}
function watch(log) {
 if(observed===log)return
 if(observed)detach()
 observed=log
 observedStart=false
 const mark=()=>{last=performance.now()}
 changes=new MutationObserver(recordChanges)
 changes.observe(log,{subtree:true,childList:true,characterData:true,attributes:true,attributeOldValue:true,
   attributeFilter:[...identityAttrs,'aria-busy','src','aria-label','href','alt','download','datetime','style','class','role']})
 sizes=new ResizeObserver(mark)
 sizes.observe(log)
 for(const el of log.querySelectorAll('video,img,audio').values())sizes.observe(el)
 mark()
}
export function dispose(){
 detach()
 lastMove=last=0
 overflow=false
}
export function run(q){
 const here=location.href==="about:blank"?"https://fixture.invalid/t/test":location.href.split(/[?#]/)[0].replace(/\/$/,'')
 if(here!==q.thread){dispose();return null}
 const cache=a.makeCache()
 const log=a.transcript(cache)
 const block=a.historyBlock(log,cache)
 if(q.action==='guard'){
    if(block!=='None')return block
    if(!log || observed!==log || !changes)return 'Changed'
    recordChanges(changes.takeRecords())
    if(identityChanged || overflow || removed.length)return 'Changed'
    if(changedSinceRead)return 'Recheck'
    if(a.historyBusy(log,cache))return 'Loading'
    if(observedLayout.some(({node,hasBox})=>rowHasLayout(node,log,cache)!==hasBox))return 'Recheck'
    // Image decoding or a layout change can invalidate a profile header
    // even when no observed DOM attribute changed.
    if(observedStart && !startEvidence(a.sampleHistory(a.messageScroller(log),log,true,cache)))return 'Recheck'
    return 'None'
 }
 if(q.action==='check' && (log||block!=='None'))return true
 if(block!=='None'){
    if(q.action!=='observe')return false
    if(log && observed!==log)watch(log)
    return {route:here,block,rows:[],transient:[],gaps:[],busy:true,callActive:block==='Call',
      bottom:false,top:false,evidence:false,reverse:false}
 }
 if(!log){if(observed)detach();return null}
 if(q.action==='settled'){
    if(observed!==log)return false
    recordChanges(changes.takeRecords())
    return performance.now()-Math.max(last,lastMove)>=130
 }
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
 const box=a.messageScroller(log)
 if(!box)return null
 const reverse=a.styleOf(box,cache).flexDirection==='column-reverse'
 const range=Math.max(0,box.scrollHeight-box.clientHeight)
 const top=reverse?-range:0,end=reverse?0:range
 if(q.action!=='observe'){
   if(a.historyBusy(log,cache))return false
   if(q.action==='restore'){
     if(!Number.isFinite(q.position)||!Number.isFinite(q.height)||q.height<=0||
        Math.abs(box.scrollHeight-q.height)>Math.min(box.clientHeight,q.height*.02)||
        log.matches('[aria-busy=true]'))return false
     box.scrollTop=Math.max(top,Math.min(end,q.position))
     lastMove=performance.now()
     return true
   }
   if(q.action==='latest')box.scrollTop=end
   if(q.action==='careful')box.scrollTop=Math.max(top,box.scrollTop-Math.max(1,box.clientHeight*.16))
   if(q.action==='older')box.scrollTop=Math.max(top,box.scrollTop-Math.max(1,box.clientHeight*(performance.now()-last<250?.32:.55)))
   if(q.action==='backtrack')box.scrollTop=Math.min(end,box.scrollTop+Math.max(1,box.clientHeight*.27))
   lastMove=performance.now()
   return true
 }
 watch(log)
 const sample=a.sampleHistory(box,log,true,cache)
 const gaps=[]
 observedLayout=[]
 const rows=readBatch(log,gaps,reverse?box:null,observedLayout,cache).map(x=>{
    const c=classifyMessageRecord(x)
    const explicit=['photo','video','audio','voice','sticker','gif','file','link','post','reel','reply','forwarded','edited','attachment','audio-call','video-call','missed-call','reaction','system','unsent','deleted']
    const kind=!c.countable && c.eventKind!=='system'?c.eventKind:explicit.includes(x.type)?x.type:x.hint??(c.countable?c.kind==='text'&&/^[\p{Extended_Pictographic}\p{Emoji_Modifier}\u200d\ufe0f\s]+$/u.test(x.content)?'emoji':c.kind:c.eventKind)
    return {id:x.id,photoCount:x.photoCount,sender:x.sender,mine:x.sender==='You',time:x.timestamp?String(x.timestamp):null,kind,text:q.logText?x.content:null,media:x.media??x.type}
 })
 recordChanges(changes.takeRecords())
 changedSinceRead=false
 identityChanged=false
 observedStart=startEvidence(sample)
 const busy=gaps.length>0||!sample.noLoading||log.matches('[aria-busy=true]')
 const transient=busy?[]:removed.splice(0)
 const lost=overflow
 if(!busy)overflow=false
 return {route:here,rows,transient,lost,gaps,gapOnly:gaps.length>0&&sample.noLoading&&!log.matches('[aria-busy=true]'),bottom:Math.abs(box.scrollTop-end)<3,top:Math.abs(box.scrollTop-top)<3,
 evidence:observedStart,
 position:box.scrollTop,height:box.scrollHeight,callActive:false,busy,reverse}
}
