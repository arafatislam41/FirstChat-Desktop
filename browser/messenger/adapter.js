import { capture, searchRoot, traverse } from './traverse.js';
import { normalizeText } from '../shared/config.js';
import { parseTimestampEvidence } from '../core/date-evidence.js';

const SEARCH_SELECTORS = [
  'input[placeholder="Search in conversation"]',
  'input[aria-label="Search in conversation"]',
  'input[placeholder="কথোপকথনে অনুসন্ধান করুন"],input[aria-label="কথোপকথনে অনুসন্ধান করুন"]',
];
const labelledMessage = '[aria-label*="Message sent"], [aria-label*="মেসেজ পাঠানো"]';
const MESSAGE_LABEL = labelledMessage + ',time[datetime]';
const messageMarker=MESSAGE_LABEL + ',[data-message-id]';
const noticeExclude=messageMarker + ',blockquote,[data-quoted-message],[role=article],[aria-hidden=true],[hidden],aside,nav,[role=navigation],[contenteditable],input,textarea,select,[role=textbox],script,style';
const excludeNoticeNode=node=>{
  if (node.closest(noticeExclude)) return true;
  const row=node.closest('[role=row]');
  if (!row) return false;
  // A timestamp can also belong to a system alert. Keep ordinary dated
  // row text and anything in a labelled or keyed message excluded.
  if (row.querySelector(labelledMessage + ',[data-message-id]')) return true;
  const alert=node.closest('[role=alert],[role=status],[role=note],[role=banner],button,[role=button]');
  return !!row.querySelector('time[datetime]') && !(alert && row.contains(alert));
};
const safeText = (element) => normalizeText(element?.innerText || element?.textContent || '');
const rectangle = (element) => element.getBoundingClientRect();

export class MessengerAdapter {
  constructor(document = globalThis.document, window = globalThis.window) {
    this.document = document;
    this.window = window;
    this.lastLoadStatus = 'STALLED';
  }
  all(selector, root = this.document) {
    return [...root.querySelectorAll(selector)];
  }
  makeCache() {
    return { styles: new Map(), rects: new Map(), vis: new Map(), visBelow: new Map() };
  }
  styleOf(el, cache) {
    if (!cache) return this.window.getComputedStyle(el);
    let s = cache.styles.get(el);
    if (!s) {
      s = this.window.getComputedStyle(el);
      cache.styles.set(el, s);
    }
    return s;
  }
  rectOf(el, cache) {
    if (!cache) return rectangle(el);
    let r = cache.rects.get(el);
    if (!r) {
      r = rectangle(el);
      cache.rects.set(el, r);
    }
    return r;
  }
  isVisible(element, allowBelowFold = false, cache = null) {
    if (!element?.isConnected) return false;
    const bucket = cache ? (allowBelowFold ? cache.visBelow : cache.vis) : null;
    if (bucket?.has(element)) return bucket.get(element);
    const box = this.rectOf(element, cache);
    const style = this.styleOf(element, cache);
    if (box.width<=0 || box.height<=0 || box.right<=0 || box.left>=this.window.innerWidth ||
        style.visibility!=='visible' || style.display==='none' || Number(style.opacity)===0) {
      bucket?.set(element, false);
      return false;
    }
    const outside=box.bottom<=0 || box.top>=this.window.innerHeight;
    if (outside && !allowBelowFold) {
      bucket?.set(element, false);
      return false;
    }
    // A scrollable dialog may have real actions beyond the viewport. An
    // invisible or clipped subtree cannot provide notice or start evidence.
    let scrollable=false;
    let checkBox=box;
    for(let parent=element.parentElement;parent;parent=parent.parentElement) {
      const s=this.styleOf(parent, cache);
      if(Number(s.opacity)===0) {
        bucket?.set(element, false);
        return false;
      }
      if(s.overflowX==='visible' && s.overflowY==='visible') continue;
      if(s.overflowX!=='visible' && parent.clientWidth===0 ||
         s.overflowY!=='visible' && parent.clientHeight===0) {
        bucket?.set(element, false);
        return false;
      }
      const rect=this.rectOf(parent, cache);
      if(/^(hidden|clip)$/.test(s.overflowX) && (checkBox.left>=rect.right || checkBox.right<=rect.left)) {
        bucket?.set(element, false);
        return false;
      }
      if(/^(hidden|clip)$/.test(s.overflowY) && (checkBox.top>=rect.bottom || checkBox.bottom<=rect.top)) {
        bucket?.set(element, false);
        return false;
      }
      if(allowBelowFold && /^(auto|scroll)$/.test(s.overflowY) && parent.scrollHeight>parent.clientHeight) {
        scrollable=true;
        checkBox={ left: checkBox.left, right: checkBox.right, top: rect.top, bottom: rect.bottom };
      }
      if(allowBelowFold && parent.matches('[role=dialog],[role=alertdialog]')) break;
    }
    const ok=!outside || scrollable;
    bucket?.set(element, ok);
    return ok;
  }
  hasLayout(node, stopAt = null, cache = null) {
    if (!node?.isConnected || node.getClientRects().length === 0) return false;
    if (node.checkVisibility && !node.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true })) return false;
    const box = this.rectOf(node, cache);
    if (box.width <= 0 || box.height <= 0) return false;
    for (let parent = node.parentElement; parent && parent !== stopAt; parent = parent.parentElement) {
      const s = this.styleOf(parent, cache);
      if (Number(s.opacity) === 0) return false;
      if (s.overflowX === 'visible' && s.overflowY === 'visible') continue;
      if ((s.overflowX !== 'visible' && parent.clientWidth === 0) ||
          (s.overflowY !== 'visible' && parent.clientHeight === 0)) return false;
      if (/^(hidden|clip)$/.test(s.overflowX) || /^(hidden|clip)$/.test(s.overflowY)) {
        const rect = this.rectOf(parent, cache);
        if (/^(hidden|clip)$/.test(s.overflowX) && (box.left >= rect.right || box.right <= rect.left)) return false;
        if (/^(hidden|clip)$/.test(s.overflowY) && (box.top >= rect.bottom || box.bottom <= rect.top)) return false;
      }
    }
    return true;
  }
  currentConversationKey() {
    return this.window.location.pathname.replace(/\/+$/u, '');
  }
  isSameConversation(key) {
    return Boolean(key) && this.currentConversationKey() === key;
  }
  transcript(cache = null) {
    return (
      this.all('[role="log"], [role="grid"]')
        .filter(
          (node) =>
            !node.closest('nav,[role=navigation],aside') &&
            (node.role === 'log' ||
              node.getAttribute('role') === 'log' ||
              node.querySelector(MESSAGE_LABEL)) &&
            this.isVisible(node, false, cache) &&
            this.rectOf(node, cache).width > 180 &&
            this.rectOf(node, cache).height > 100,
        )
        .sort((a, b) => this.rectOf(b, cache).height - this.rectOf(a, cache).height)[0] || null
    );
  }
  findSearchInput() {
    return (
      SEARCH_SELECTORS.flatMap((selector) => this.all(selector)).find(
        (node) =>
          this.isVisible(node) &&
          ['search', 'text'].includes(node.type) &&
          !node.disabled &&
          !node.readOnly &&
          !node.closest(
            '[contenteditable],form,nav,[role=navigation],[role=log],[role=grid],[role=row]',
          ),
      ) || null
    );
  }
  buttonByLabel(labels) {
    const expected = new Set(labels.map(normalizeText));
    return (
      this.all('[role="button"], button').find(
        (node) =>
          this.isVisible(node) &&
          (!labels.includes('Search') || rectangle(node).left > this.window.innerWidth * 0.5) &&
          !node.closest(
            '[role=grid],form,[contenteditable],[role="log"],nav,[role="navigation"],[role="row"]',
          ) &&
          expected.has(normalizeText(node.getAttribute('aria-label') || node.innerText)),
      ) || null
    );
  }
  async waitFor(find, context, attempts = 12, delay = 250) {
    for (let attempt = 0; attempt < attempts; attempt += 1) {
      context.throwIfCancelled();
      const value = find();
      if (value) return value;
      await context.wait(delay);
    }
    return null;
  }
  async prepareSearch(context, conversationKey) {
    if (!this.isSameConversation(conversationKey))
      throw new Error('Conversation changed before search could be opened.');
    if (this.findSearchInput()) return true;
    let search = this.buttonByLabel(['Search', 'সার্চ']);
    if (!search) {
      const information = this.buttonByLabel(['Conversation information', 'চ্যাটের তথ্য']);
      if (!information) return false;
      context.throwIfCancelled();
      if (!this.isSameConversation(conversationKey))
        throw new Error('Conversation changed before opening search.');
      information.click();
      search = await this.waitFor(() => this.buttonByLabel(['Search', 'সার্চ']), context);
    }
    if (!search) return false;
    context.throwIfCancelled();
    if (!this.isSameConversation(conversationKey))
      throw new Error('Conversation changed before opening search.');
    search.click();
    return Boolean(await this.waitFor(() => this.findSearchInput(), context));
  }
  setSearchValue(input, value, context, conversationKey) {
    context.throwIfCancelled();
    if (!this.isSameConversation(conversationKey))
      throw new Error('Conversation changed before search input.');
    if (input !== this.findSearchInput() || input.closest('[contenteditable="true"]'))
      throw new Error('Conversation search field was replaced.');
    input.focus({ preventScroll: true });
    const setter = Object.getOwnPropertyDescriptor(this.window.HTMLInputElement.prototype, 'value')?.set;
    if (!setter) throw new Error('Unable to set the conversation search field.');
    const verify = () => {
      context.throwIfCancelled();
      if (!this.isSameConversation(conversationKey) || input !== this.findSearchInput())
        throw Error('Search changed');
    };
    verify();
    if (value) this.prior = capture(searchRoot(input));
    setter.call(input, value);
    input.dispatchEvent(new this.window.Event('input', { bubbles: true }));
    if (!value) return;
    verify();
    if (input.value !== value) throw Error('Search value changed');
    input.dispatchEvent(
      new this.window.KeyboardEvent('keydown', {
        key: 'Enter',
        code: 'Enter',
        bubbles: true,
        cancelable: true,
      }),
    );
    verify();
    if (input.value !== value) throw Error('Search value changed');
    input.dispatchEvent(
      new this.window.KeyboardEvent('keyup', {
        key: 'Enter',
        code: 'Enter',
        bubbles: true,
        cancelable: true,
      }),
    );
  }
  resultRows(keyword) {
    const field = this.findSearchInput();
    if (!field || normalizeText(field.value) !== normalizeText(keyword)) return [];
    const fieldBox = rectangle(field);
    const unique = new Set();
    const root = searchRoot(field);
    const counted = Array.from(root.querySelectorAll('[role=status]')).some(
      (x) => this.isVisible(x) && /^\d[\d,]* results?$/i.test(x.textContent.trim()),
    );
    for (const abbr of this.all(
      'abbr,[role=button] [role=heading],[role=button] h3',
      searchRoot(field),
    )) {
      if (this.prior?.get(abbr) === normalizeText(abbr.textContent)) continue;
      const row = abbr.closest('[role="button"]');
      if (
        !row ||
        (!abbr.matches('abbr') && !row.querySelector('[role=group],abbr')) ||
        row.closest('[role=grid],[role=log],nav,[role=navigation],a,form,[contenteditable]') ||
        row.querySelector('input,button,a,[role=button]') ||
        /^(send|call|delete|block|report)\b/i.test(row.getAttribute('aria-label') || '')
      )
        continue;
      const box = rectangle(row);
      const text = safeText(row);
      if (
        box.width < 105 ||
        box.height < 24 ||
        box.height > 240 ||
        box.right < fieldBox.left ||
        box.left > fieldBox.right ||
        box.left < fieldBox.left - 150 ||
        (!text.includes(normalizeText(keyword)) &&
          !(counted && row.querySelector('h3,[role=heading]') && row.querySelector('[role=group]')))
      )
        continue;
      unique.add(row);
    }
    return [...unique].sort((a, b) => rectangle(a).top - rectangle(b).top);
  }
  rowEvidence(row) {
    if (row?.nav) return row.evidence;
    return parseTimestampEvidence(row?.querySelector('abbr')?.textContent || '', {
      source: 'search-result-date',
    });
  }
  rowFingerprint(row) {
    if (row?.nav) return row.fingerprint;
    return `${row.getAttribute?.('data-message-id') ?? ''}|${safeText(row).slice(0, 180)}|${row.querySelector('abbr')?.textContent?.trim() || ''}`;
  }
  chooseOldestVisibleRow(rows) {
    const dated = rows
      .map((row) => ({ row, evidence: this.rowEvidence(row) }))
      .filter((item) => Number.isFinite(item.evidence?.timestamp));
    if (dated.length)
      return dated.sort(
        (a, b) =>
          (this.target
            ? Math.abs(a.evidence.timestamp - this.target) - Math.abs(b.evidence.timestamp - this.target)
            : a.evidence.timestamp - b.evidence.timestamp) ||
          rectangle(b.row).top - rectangle(a.row).top,
      )[0].row;
    return rows.length === 1 ? rows[0] : null;
  }
  scrollParent(element, reject = () => false) {
    for (
      let parent = element?.parentElement;
      parent && parent !== this.document.body;
      parent = parent.parentElement
    ) {
      const style = this.window.getComputedStyle(parent);
      if (
        parent.clientHeight > 80 &&
        parent.scrollHeight > parent.clientHeight + 1 &&
        /auto|scroll/u.test(style.overflowY) &&
        !reject(parent)
      )
        return parent;
    }
    return null;
  }
  resultPane(row) {
    return this.scrollParent(
      row,
      (parent) =>
        parent.contains(this.findSearchInput()) || Boolean(parent.querySelector('[role="log"]')),
    );
  }
  async loadResults(keyword, context, onProgress) {
    return traverse(this, keyword, context, onProgress);
  }
  closeSearch(context, key) {
    const input = this.findSearchInput();
    const close = searchRoot(input)?.querySelector(
      'button[aria-label="Close search"],[role=button][aria-label="Close search"]',
    );
    context.throwIfCancelled();
    if (this.isSameConversation(key) && close && this.isVisible(close)) close.click();
  }
  visibleTimestampEvidence(keyword = '') {
    const log = this.transcript();
    if (!log) return [];
    const bounds = rectangle(log);
    const word = normalizeText(keyword);
    const output = [];
    for (const node of this.all(MESSAGE_LABEL, log)) {
      const box = rectangle(node);
      if (box.height <= 0 || box.bottom <= bounds.top || box.top >= bounds.bottom) continue;
      const evidence = parseTimestampEvidence(
        node.getAttribute('datetime') || (node.getAttribute('aria-label') || '').split(/ by /i, 1)[0],
        { source: 'message-accessibility-label' },
      );
      if (evidence?.precision >= 3 && Number.isFinite(evidence.timestamp))
        output.push({
          evidence,
          exactMatch: word
            ? safeText(
                node.matches('time') ? node.closest('[role=row],[data-message-id]') || node : node,
              ).includes(word) ||
              normalizeText(
                (node.getAttribute('aria-label') || '').match(
                  /^(?:Enter,\s*)?Message sent [^\n]*? by [^:\n]+:\s*([\s\S]*)/i,
                )?.[1] || '',
              ).includes(word)
            : false,
          distance: Math.abs((box.top + box.bottom - bounds.top - bounds.bottom) / 2),
        });
    }
    return output.sort((a, b) => Number(b.exactMatch) - Number(a.exactMatch) || a.distance - b.distance);
  }
  async jumpToRow(keyword, row, context, expectedEvidence, conversationKey) {
    if (row.nav) {
      context.throwIfCancelled();
      if (
        !this.isSameConversation(conversationKey) ||
        (expectedEvidence && row.time !== expectedEvidence.timestamp)
      )
        return null;
      const verified = this.visibleTimestampEvidence(keyword).find(
        (x) => x.exactMatch && x.evidence.timestamp === row.time,
      );
      return verified
        ? { fingerprint: row.fingerprint, evidence: verified.evidence, exactMatch: true }
        : null;
    }
    // Count structurally verified fuzzy search rows, but only navigate to literal hits.
    if (!safeText(row).includes(normalizeText(keyword))) return null;
    const fingerprint = this.rowFingerprint(row);
    const matching = this.resultRows(keyword).filter(
      (item) => this.rowFingerprint(item) === fingerprint,
    );
    const current = matching.includes(row) ? row : matching.length === 1 ? matching[0] : null;
    if (!current || !current.isConnected) return null;
    context.throwIfCancelled();
    if (!this.isSameConversation(conversationKey)) throw new Error('Conversation changed before jump.');
    current.scrollIntoView({ block: 'nearest', behavior: 'instant' });
    await context.wait(200);
    context.throwIfCancelled();
    if (!this.isSameConversation(conversationKey)) throw new Error('Conversation changed before jump.');
    if (
      !this.isVisible(current) ||
      !this.resultRows(keyword).includes(current) ||
      this.rowFingerprint(current) !== fingerprint
    )
      return null;
    const before = this.visibleTimestampEvidence(keyword);
    const rowDate = this.rowEvidence(current);
    let prior = null;
    current.click();
    for (let attempt = 0; attempt < 12; attempt += 1) {
      await context.wait(350);
      if (!this.isSameConversation(conversationKey))
        throw new Error('Conversation changed while verifying a jump.');
      const entries = this.visibleTimestampEvidence(keyword);
      const selected = entries.find((entry) => {
        const t = entry.evidence.timestamp;
        if (!Number.isFinite(t) || !entry.exactMatch) return false;
        if (expectedEvidence?.timestamp != null) return t === expectedEvidence.timestamp;
        if (rowDate?.lowerBound != null && (t < rowDate.lowerBound || t > rowDate.upperBound))
          return false;
        return (
          !before.some((old) => old.exactMatch && old.evidence.timestamp === t) ||
          (rowDate?.confidence === 'EXACT' && t === rowDate.timestamp)
        );
      });
      if (!selected) {
        prior = null;
        continue;
      }
      if (prior === selected.evidence.timestamp)
        return { fingerprint, evidence: selected.evidence, exactMatch: true };
      prior = selected.evidence.timestamp;
    }
    return null;
  }
  messageScroller(transcript = this.transcript()) {
    if (!transcript) return null;
    if (
      this.scroller &&
      transcript.contains(this.scroller) &&
      this.isVisible(this.scroller) &&
      this.scroller.scrollHeight > this.scroller.clientHeight
    )
      return this.scroller;
    const candidates = [transcript, ...this.all('div', transcript)].filter(
      (node) =>
        node.clientHeight > 100 &&
        node.scrollHeight > node.clientHeight + 2 &&
        /auto|scroll/u.test(this.window.getComputedStyle(node).overflowY),
    );
    return (this.scroller = candidates.sort((a, b) => b.clientHeight - a.clientHeight)[0] || transcript);
  }
  // Read only the text of visible notices. Never inspect typed credentials,
  // form values, message bodies, quoted content or unrelated side panels.
  noticeText(el, allowBelowFold = false, includeLabel = true, cache = null) {
    if (excludeNoticeNode(el)) return '';
    const walker=this.document.createTreeWalker(el,this.window.NodeFilter.SHOW_TEXT);
    let value=includeLabel ? (el.getAttribute('aria-label')||'').slice(0,2400) : '';
    for(let node=walker.nextNode();node && value.length<2400;node=walker.nextNode()){
      const owner=node.parentElement;
      if(excludeNoticeNode(owner) || (owner!==el && !this.isVisible(owner,allowBelowFold,cache)))continue;
      value+=' '+node.nodeValue.slice(0,2400-value.length);
    }
    return normalizeText(value);
  }
  historyBlock(log, cache = null) {
    if (this.window.navigator.onLine === false) return 'Offline';
    cache = cache || this.makeCache();
    const notice = '[role=alert],[role=status],[role=banner],[role=note],[role=dialog],[role=alertdialog]';
    const main=log?.closest('main,[role=main]');
    const nodes = new Set(this.all(notice));
    if (log) {
      for (const el of this.all('div,section,p,header,button,[role=button]',log)) {
        if (!excludeNoticeNode(el) && !el.querySelector(messageMarker)) nodes.add(el);
      }
    }
    let result = 'None';
    for (const el of nodes) {
      if (excludeNoticeNode(el) || !this.isVisible(el, false, cache)) continue;
      const dialog=el.matches('[role=dialog],[role=alertdialog]');
      if (log && !log.contains(el) && !dialog &&
          (!main || !el.matches('[role=alert],[role=status],[role=banner]') ||
           el.closest('main,[role=main]')!==main)) continue;
      if (dialog && [el,...this.all('[aria-label],[data-call-type]',el)].some(n=>
          !excludeNoticeNode(n) && this.isVisible(n,true,cache) && (n.hasAttribute('data-call-type') ||
        /incoming call|answer call|decline call|end call|incoming (audio|video) call|কল ধরুন|কল শেষ|ইনকামিং কল/i.test(n.getAttribute('aria-label')||''))))
        return 'Call';
      // Give visible controls a separate allowance even after long explanatory copy.
      const actions=el.matches(notice) ? [
        ...this.all('button,[role=button]',el),
        ...this.all('[aria-label]:not(button):not([role=button])',el)
      ].filter(n=>!excludeNoticeNode(n) && this.isVisible(n,dialog,cache)).slice(0,32)
        .map(n=>this.noticeText(n,dialog,true,cache).slice(0,180)).join(' ') : '';
      const text=this.noticeText(el,dialog,true,cache)+' '+actions;
      if (/(?:log|sign) in (?:again|to (?:messenger|facebook))|session (?:has )?expired|আবার লগ ইন|সেশন শেষ/u.test(text))
        return 'Login';
      if (/enter (?:your )?(?:\d[ -]digit )?pin|restore (?:your )?(?:messages|chat|history)|sync now|sync your (?:chat|message)|পিন (?:দিন|লিখুন)|(?:বার্তা|মেসেজ|চ্যাট) পুনরুদ্ধার|এখন সিঙ্ক/u.test(text))
        return 'Restore';
      if (/you(?:'re|’re| are) offline|no internet(?: connection)?|waiting for (?:a )?(?:network|connection)|reconnecting|ইন্টারনেট সংযোগ নেই|অফলাইনে আছেন/u.test(text))
        result='Offline';
      else if (/syncing (?:your )?(?:chat|message|history)|restoring (?:your )?(?:chat|message|history)|(?:মেসেজ|বার্তা|চ্যাট) সিঙ্ক হচ্ছে/u.test(text)) {
        if (result!=='Offline') result='Syncing';
      } else if (result==='None' && /missing messages|history (?:is )?unavailable|messages (?:are )?unavailable|পুরোনো বার্তা পাওয়া যাচ্ছে না/u.test(text))
        result='Unavailable';
    }
    // A cold start may show only a loading indicator before the transcript mounts.
    if (!log && result==='None' && this.all('[aria-busy=true],[role=progressbar]').some(el=>
      el.closest('main,[role=main]') && !excludeNoticeNode(el) && this.isVisible(el, false, cache))) return 'Loading';
    return result;
  }
  historyBusy(log, cache = null) {
    return log.matches('[aria-busy=true]') ||
      this.all('[aria-busy=true],[role=progressbar]',log).some(node =>
        !node.closest('blockquote,[data-quoted-message],[aria-hidden=true],[hidden],[role=separator]') &&
        this.hasLayout(node, log, cache));
  }
  sampleHistory(container, transcript = this.transcript(), boundaryOnly = false, cache = null) {
    if (!transcript || !container) return { atBoundary: false, stable: false, noLoading: false };
    cache = cache || this.makeCache();
    const reverse = this.styleOf(container, cache).flexDirection === 'column-reverse';
    const top = reverse ? container.clientHeight - container.scrollHeight : 0;
    const atBoundary = Math.abs(container.scrollTop - top) <= 3;
    const noLoading = !this.historyBusy(transcript, cache);
    if (boundaryOnly && !atBoundary) return { atBoundary, noLoading };
    let first, firstTop = Infinity;
    for (const node of this.all(MESSAGE_LABEL, transcript)) {
      if (node.closest('[aria-hidden=true],blockquote,[data-quoted-message]') || !this.isVisible(node, false, cache)) continue;
      const y = this.rectOf(node, cache).top;
      if (y < firstTop) { first = node; firstTop = y; }
    }
    const stamp = first
      ? parseTimestampEvidence(
          first.getAttribute('datetime') ||
            (first.getAttribute('aria-label') || '').split(/ by /i, 1)[0],
          { source: 'message-accessibility-label' },
        )
      : null;
    const earliestTimestamp = stamp?.precision >= 3 ? stamp : null;
    if (!first) firstTop = this.rectOf(transcript, cache).top;
    const pinned = node => {
      for(let el=node;el && el!==transcript;el=el.parentElement)
        if (['fixed','sticky','absolute'].includes(this.styleOf(el, cache).position)) return true;
      return false;
    };
    const outsideMessage = node => !excludeNoticeNode(node) && !node.querySelector(messageMarker);
    const headers = this.all('header,[role=banner],[role=heading],h2,h3,[role=note]', transcript).filter(
      (e) =>
        this.isVisible(e, false, cache) &&
        outsideMessage(e) && !pinned(e) &&
        this.rectOf(e, cache).bottom <= firstTop + 1,
    );
    const head = headers.map(e=>this.noticeText(e, false, true, cache)).join(' ').slice(0, 2400);
    const blocked = /missing messages|sync your (?:chat|message)|history (?:is )?unavailable|restore (?:your )?(?:messages|chat|history)|enter (?:your )?pin to restore|মেসেজ পুনরুদ্ধার|বার্তা পুনরুদ্ধার|পিন দিন/i;
    const restricted = atBoundary && this.all('header,div,section,[role=alert],[role=banner],[role=note]',transcript)
        .some(e=>outsideMessage(e) && this.isVisible(e, false, cache) && blocked.test(this.noticeText(e, false, true, cache)));
    return {
      atBoundary,
      restricted: restricted || blocked.test(head),
      noLoading,
      earliestTimestamp,
      profileHeader: headers.some(
        (h) => this.all('img',h).some(img=>!excludeNoticeNode(img) && this.isVisible(img, false, cache)) &&
          this.all('h2,h3,[role=heading]',h).some(title=>this.isVisible(title, false, cache) && this.noticeText(title,false,false,cache).length>0),
      ),
      encryptionNotice: /end.to.end encryption|secured with end.to.end|এন্ড টু এন্ড এনক্রিপ/u.test(head),
      introduction: /started a conversation|conversation began|কথোপকথন শুরু/u.test(head),
    };
  }
}
