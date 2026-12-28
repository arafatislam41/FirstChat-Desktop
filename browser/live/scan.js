
import { isReelLink } from '../analytics/count-policy.js';

import { parseTimestampEvidence } from '../core/date-evidence.js';

const messageLabel =
  '[aria-label^="Enter, মেসেজ পাঠানো"],[aria-label^="Enter, Message sent "],[aria-label^="Message sent "],[aria-label^="মেসেজ পাঠানো"]';
const selector = '[data-message-id],' + messageLabel;
const ownMetadata = n => !n.closest('blockquote,[data-quoted-message],[aria-hidden=true],[role=separator]');
function messageContainer(label, log) {
  if (label.hasAttribute('data-message-id')) return label;
  const nested = [...label.querySelectorAll('[data-message-id]')].filter(n =>
    !n.closest('blockquote,[data-quoted-message],[role=separator]'));
  if (nested.length) return nested.length === 1 ? nested[0] : label;
  for (let p = label.parentElement; p && p !== log; p = p.parentElement) {
    if (p.hasAttribute('data-message-id')) return p;
    if ([...p.querySelectorAll(messageLabel)].filter(ownMetadata).length !== 1) break;
    const ids = [...p.querySelectorAll('[data-message-id]')].filter(ownMetadata);
    if (ids.length === 1) return ids[0];
    if (ids.length > 1) break;
  }
  return label;
}
// Use player and event metadata. Ordinary text mentioning a call is still a message.
function mediaKind(node, labelled) {
  const declared = (node.getAttribute('data-message-type') || labelled.getAttribute('data-message-type') || '')
    .trim().toLowerCase().replace(/[_ ]/g, '-');
  if (/unsent|deleted|reaction/.test(declared)) return declared;
  const own = selector => [...node.querySelectorAll(selector)].filter(n =>
    !n.closest('blockquote,[data-quoted-message],[aria-hidden=true]'));
  const call = node.getAttribute('data-call-type') || own('[data-call-type]')[0]?.getAttribute('data-call-type');
  const card = own('[aria-label]').map(n => n.getAttribute('aria-label')).find(x =>
    /^(?:(?:missed|incoming|outgoing) )?(?:audio|video|voice) call(?: ended)?$|^(?:মিসড |ইনকামিং )?(?:অডিও|ভিডিও|ভয়েস|ভয়েস) কল$/iu.test(x));
  const event = call || (declared.includes('call') ? declared : '') || card ||
    (node.hasAttribute('data-call-duration') ? 'call' : '');
  if (event) return /missed|মিসড/i.test(event) ? 'missed-call' :
    /video|ভিডিও/i.test(event) ? 'video-call' : 'audio-call';
  if (/^(voice|voice-?message|voice-?note|audio-?message|ptt)$/.test(declared) ||
      own('[data-voice-message], [aria-label]').some(n => n.hasAttribute('data-voice-message') ||
        /^(?:(?:play|pause|resume) )?(?:voice (?:message|note)|audio message)|^(?:ভয়েস|ভয়েস|অডিও) (?:মেসেজ|বার্তা)/iu.test(n.getAttribute('aria-label'))) ||
      (own('audio').length && !own('a[download]').length && declared !== 'file')) return 'voice';
  return declared;
}
// Collect evidence and rows in one synchronous read. A mounted slot without
// a layout box is evidence of work left, never a counted message.
export function rowHasLayout(node, stopAt = null, cache = null) {
  if (!node?.isConnected || node.getClientRects().length === 0) return false;
  if (node.checkVisibility && !node.checkVisibility({checkOpacity:true, checkVisibilityCSS:true})) return false;
  const rectOf = el => {
    if (!cache) return el.getBoundingClientRect();
    let r = cache.rects.get(el);
    if (!r) { r = el.getBoundingClientRect(); cache.rects.set(el, r); }
    return r;
  };
  const styleOf = el => {
    if (!cache) return getComputedStyle(el);
    let s = cache.styles.get(el);
    if (!s) { s = getComputedStyle(el); cache.styles.set(el, s); }
    return s;
  };
  const box = rectOf(node);
  if (box.width <= 0 || box.height <= 0) return false;
  for (let p = node.parentElement; p && p !== stopAt; p = p.parentElement) {
    const s = styleOf(p);
    if (Number(s.opacity) === 0) return false;
    if (s.overflowX === 'visible' && s.overflowY === 'visible') continue;
    if ((s.overflowX !== 'visible' && p.clientWidth === 0) ||
        (s.overflowY !== 'visible' && p.clientHeight === 0)) return false;
    if (/^(hidden|clip)$/.test(s.overflowX) || /^(hidden|clip)$/.test(s.overflowY)) {
      const rect = rectOf(p);
      if (/^(hidden|clip)$/.test(s.overflowX) && (box.left >= rect.right || box.right <= rect.left)) return false;
      if (/^(hidden|clip)$/.test(s.overflowY) && (box.top >= rect.bottom || box.bottom <= rect.top)) return false;
    }
  }
  return true;
}
export function readBatch(log, gaps = [], reverseBox = null, layout = null, cache = null) {
  const marker = '[role=progressbar],[aria-busy=true]';
  const excluded = 'blockquote,[data-quoted-message],[role=separator]';
  const pairs = new Map(), slots = [];
  for (const n of log.querySelectorAll(selector + ',' + marker)) {
    if (n.closest(excluded) || n.parentElement?.closest('[data-message-id]')) continue;
    if (!n.dataset.messageId && n.matches(messageLabel)) {
      const bubble = messageContainer(n, log);
      if (bubble !== n && !bubble.closest(excluded)) {
        if (!n.closest('[aria-hidden=true]')) pairs.set(bubble, n);
        continue;
      }
      if (n.querySelector('[data-message-id]') || n.parentElement?.closest(messageLabel)) continue;
    } else if (!n.dataset.messageId && n.parentElement?.closest(marker)) continue;
    slots.push(n);
  }
  // column-reverse reorders direct flex children, not rows inside a single wrapper.
  if (reverseBox && slots.every(n => reverseBox.contains(n))) {
    const groups = new Map();
    for (const node of slots) {
      let root = node;
      while (root.parentElement && root.parentElement !== reverseBox) root = root.parentElement;
      if (!groups.has(root)) groups.set(root, []);
      groups.get(root).push(node);
    }
    slots.splice(0, slots.length, ...[...groups.values()].reverse().flat());
  }
  const visibleIds = new Set(), pending = new Set(), rows = [];
  for (const node of slots) {
      const id = node.dataset.messageId;
      const loading = node.matches(marker) || node.closest('[role=progressbar]');
      const hasBox = rowHasLayout(node, log, cache);
      if (layout) layout.push({node,hasBox});
      const mounted = hasBox && !node.closest('[aria-hidden=true]');
      if (loading || !mounted) {
        if (id || (!loading && node.matches(messageLabel)) || (loading && mounted)) pending.add(node);
        continue;
      }
      // A reply and its quote can each have a timestamp and an author.
      // Missing metadata on the reply must stay unknown.
      const own = selector => [...node.querySelectorAll(selector)].filter(ownMetadata);
      const labelled =
        pairs.get(node) ||
        (node.matches?.(messageLabel) ? node : own(messageLabel)[0] || node);
      const label = labelled.getAttribute('aria-label') || '';
      const sender =
        node.getAttribute('data-sender') ||
        label.match(/^(?:Enter,\s*)?Message sent [^\n]*? by ([^:\n]{1,100})(?::|$)/i)?.[1]?.trim() || label.match(/(?:প্রেরক|পাঠিয়েছেন|পাঠিয়েছেন)\s+([^:\n]{1,100})(?::|$)/u)?.[1]?.trim();
      const time = own('time[datetime]')[0]?.dateTime || label.split(/ by /i, 1)[0];
      const timestamp = parseTimestampEvidence(time)?.timestamp;
      // Restrict every attachment check to the current bubble, including links.
      const photos = own('img[alt="Photo" i],img[alt="ছবি"],img[alt^="May be an image" i],a[href*="/photo"] img');
      const photoItems = new Set(photos.map(img => img.closest('a[href*="/photo"]') || img));
      const links = [
        ...(node.matches?.('a[href]') ? [node] : []),
        ...own('a[href]'),
      ]
        .filter((a) => !a.closest('[aria-hidden=true]'))
        .map((a) => a.getAttribute('href') || '');
      const reel = links.some((x) => isReelLink(x) || /^\/(?:share\/r|reels?)\/[\w-]+/i.test(x));
      const link = links.some(
        (x) =>
          /^https?:\/\//i.test(x) &&
          !/^https?:\/\/(?:\w+\.)?facebook\.com\/(?:photo|messages|profile\.php|people)(?:[.?/]|$)/i.test(
            x,
          ),
      );
      const type = mediaKind(node, labelled) ||
        (own('a[download]').length ? 'file' : reel ? 'reel' : links.some(h=>/\/posts\//.test(h)) ? 'post' :
         own('video').length ? 'video' : own('audio').length ? 'audio' :
         own('img[alt="Sticker"]').length ? 'sticker' : photos.length ? 'photo' : link ? 'link' : 'text');
      const record = {
        photoCount: type === 'photo' ? photoItems.size : 0,
        id: node.getAttribute('data-message-id') || undefined,
        sender:
          node.getAttribute('data-is-self') === 'true' || /^(you|আপনি)$/i.test(sender || '')
            ? 'You'
            : sender,
        timestamp,
        type,
        hint:node.hasAttribute?.("data-forwarded")?"forwarded":node.hasAttribute?.("data-edited")?"edited":node.querySelector("blockquote,[data-quoted-message]")?"reply":own("a[download]").length?"file":links.some(h=>/\/posts\//.test(h))?"post":own('img[alt="GIF" i]').length?"gif":null,
        media:node.getAttribute("data-message-id")?null:[type,node.querySelectorAll("img,video,audio").length,links.length].join("-"),
        ...{
          link: { share: {} },
          reel: { reel: true },
          photo: { photos: [{}] },
          video: { videos: [{}] },
          voice: { audio_files: [{}] },
          audio: { audio_files: [{}] },
          sticker: { sticker: {} },
        }[type],
        content: node.innerText || label.match(/ by [^:\n]+:\s*([\s\S]*)/i)?.[1] || undefined,
      };
      // A shell with an ID may still hydrate. Never turn it into a system event.
      if (id && !record.content?.trim() && !record.hint && /^(text|unknown)$/.test(type)) {
        pending.add(node);
        continue;
      }
      rows.push(record);
      if (id) visibleIds.add(id);
  }
  if (pending.size) {
    const seen = new Set();
    const ids = slots.map(node => {
      const id = node.dataset.messageId;
      if (!id || (pending.has(node) && (visibleIds.has(id) || seen.has(id)))) return null;
      seen.add(id);
      return id;
    });
    let right = null, left = null;
    const next = new Array(ids.length);
    for (let i = ids.length - 1; i >= 0; i--) {
      next[i] = right;
      if (ids[i]) right = ids[i];
    }
    slots.forEach((node, i) => {
      const id = ids[i];
      if (pending.has(node) && (id || (!node.dataset.messageId && left && next[i])))
        gaps.push({left, id, right: next[i]});
      if (id) left = id;
    });
  }
  return rows;
}
