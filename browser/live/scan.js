
import { isReelLink } from '../analytics/count-policy.js';

import { parseTimestampEvidence } from '../core/date-evidence.js';

const messageLabel =
  '[aria-label^="Enter, মেসেজ পাঠানো"],[aria-label^="Enter, Message sent "],[aria-label^="Message sent "],[aria-label^="মেসেজ পাঠানো"]';
const selector = '[data-message-id],' + messageLabel;
function messageContainer(label, log) {
  if (label.hasAttribute('data-message-id')) return label;
  for (let p = label.parentElement; p && p !== log; p = p.parentElement) {
    if (p.hasAttribute('data-message-id')) return p;
    if (p.querySelectorAll(messageLabel).length !== 1) break;
    const ids = p.querySelectorAll('[data-message-id]');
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
export function readBatch(log, gaps = []) {
  const marker = '[role=progressbar],[aria-busy=true]';
  const slots = [...log.querySelectorAll(selector + ',' + marker)].filter(n =>
    !n.parentElement?.closest(selector) &&
    !n.closest('blockquote,[data-quoted-message],[aria-hidden=true],[role=separator]'));
  const rows = [], visibleIds = new Set(), pending = [];
  for (const node of slots) {
    const id = node.dataset.messageId;
    const loading = node.matches(marker) || node.closest('[role=progressbar]');
    if (loading || !node.getClientRects().length) {
      if (id || (!loading && node.matches(messageLabel)) || (loading && node.getClientRects().length))
        pending.push(node);
      continue;
    }
    rows.push(node);
    if (id) visibleIds.add(id);
  }
  if (pending.length) {
    const ids = slots.map(n => n.dataset.messageId || null);
    const seen = new Set();
    let previous = null;
    const next = new Array(ids.length);
    for (let i = ids.length - 1, right = null; i >= 0; i--) {
      next[i] = right;
      if (ids[i]) right = ids[i];
    }
    const hidden = new Set(pending);
    slots.forEach((node, i) => {
      const id = ids[i];
      if (hidden.has(node) && (id ? !visibleIds.has(id) && !seen.has(id) : previous && next[i])) {
        gaps.push({left: previous, id, right: next[i]});
        if (id) seen.add(id);
      }
      if (id && (!hidden.has(node) || !visibleIds.has(id))) previous = id;
    });
  }
  // Pair accessibility controls only with their own bubble. An adjacent
  // unlabelled photo or shared post is still a separate message.
  const pairs = new Map();
  const mounted = new Set(rows);
  for (const row of rows) {
    if (!row.matches?.(messageLabel)) continue;
    const bubble = messageContainer(row, log);
    if (bubble !== row && mounted.has(bubble)) pairs.set(bubble, row);
  }
  const paired = new Set(pairs.values());
  return rows
    .filter((n) => !paired.has(n))
    .map((node) => {
      const labelled =
        pairs.get(node) ||
        (node.matches?.(messageLabel) ? node : node.querySelector(messageLabel) || node);
      const label = labelled.getAttribute('aria-label') || '';
      const sender =
        node.getAttribute('data-sender') ||
        label.match(/^(?:Enter,\s*)?Message sent [^\n]*? by ([^:\n]{1,100})(?::|$)/i)?.[1]?.trim() || label.match(/(?:প্রেরক|পাঠিয়েছেন|পাঠিয়েছেন)\s+([^:\n]{1,100})(?::|$)/u)?.[1]?.trim();
      const time = node.querySelector('time[datetime]')?.dateTime || label.split(/ by /i, 1)[0];
      const timestamp = parseTimestampEvidence(time)?.timestamp;
      // Restrict every attachment check to the current bubble, including links.
      const own = selector => [...node.querySelectorAll(selector)].filter(
        n => !n.closest('blockquote,[data-quoted-message],[aria-hidden=true]'));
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
         link ? 'link' : own('video').length ? 'video' :
         own('audio').length ? 'audio' : own('img[alt="Sticker"]').length ? 'sticker' :
         photos.length ? 'photo' : 'text');
      return {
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
    });
}
