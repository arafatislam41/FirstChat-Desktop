import { normalizeText } from '../shared/config.js';
export function searchRoot(input) {
  if (!input) return null;
  let fallback = input.parentElement;
  for (let p = input.parentElement; p && p !== input.ownerDocument?.body; p = p.parentElement) {
    if (p.querySelector('[role=log],[role=grid],nav,[role=navigation],[contenteditable=true]')) break;
    if (p.matches('aside,[role=complementary],[role=dialog]')) return p;
    if (p.querySelector('[role=status],[aria-live]')) {
      fallback = p;
      if (p.querySelector('[role=button] abbr,[role=button] [role=heading],[role=button] h3')) return p;
    }
  }
  return fallback;
}
const marks = '[role=status],[aria-live],[aria-posinset],button[aria-label],[role=button][aria-label]';
export function capture(root) {
  const seen = new WeakMap();
  for (const e of root?.querySelectorAll(
    marks + ',abbr,[role=button] [role=heading],[role=button] h3',
  ) || [])
    seen.set(e, normalizeText(e.textContent));
  return seen;
}
export function inspect(adapter, word) {
  const input = adapter.findSearchInput(),
    root = searchRoot(input);
  if (!root || normalizeText(input.value) !== normalizeText(word)) return { missing: true };
  const fresh = (e) => {
    if (adapter.prior?.get(e) === normalizeText(e.textContent)) return false;
    adapter.prior?.delete(e);
    return true;
  };
  const busy =
    root.matches('[aria-busy=true]') ||
    [...root.querySelectorAll('[aria-busy=true],[role=progressbar]')].some((e) => adapter.isVisible(e));
  const info = [...root.querySelectorAll(marks)].filter(
    (e) => adapter.isVisible(e) && !e.closest('[role=log],[role=grid],nav,[contenteditable]'),
  );
  const labels = info
    .filter((e) => e.matches('[role=status],[aria-live]') && fresh(e))
    .map((e) => normalizeText(e.textContent).replace(/[০-৯]/g, (x) => String('০১২৩৪৫৬৭৮৯'.indexOf(x))));
  const position = labels.map((x) => x.match(/^(\d+)\s*(?:of|\/|এর মধ্যে)\s*(\d+)$/)).find(Boolean);
  const count = labels.map((x) => x.match(/^([\d,]+) results?$/)).find(Boolean);
  const older = info.find(
    (e) =>
      e.matches('button,[role=button]') &&
      /^(older results?|previous result|previous match|আগের ফল)$/i.test(
        e.getAttribute('aria-label') || '',
      ),
  );
  return {
    root,
    busy,
    older,
    index: Number(position?.[1]),
    total: Number(position?.[2] ?? count?.[1].replaceAll(',', '')),
    zero: labels.some((x) =>
      /^(no (?:results|messages|matches)(?: found)?|0 results|কোনো ফলাফল পাওয়া যায়নি)[.!।]?$/.test(x),
    ),
    end: labels.some((x) =>
      /^(end of results|no more results|all results loaded|আর কোনো ফল নেই)[.!।]?$/.test(x),
    ),
  };
}
const disabled = (e) => e && (e.disabled || e.getAttribute?.('aria-disabled') === 'true');
export async function traverse(a, word, ctx, progress) {
  a.lastLoadStatus = 'STALLED';
  const route = a.currentConversationKey();
  const saved =
    a.pending?.word === word && a.pending.route === route ? a.pending : { route, word, seen: new Set() };
  a.pending = saved;
  const seen = saved.seen;
  const visited = new Set();
  let best = saved.best ?? null,
    prior = '',
    idle = 0,
    confirm = 0,
    previousIndex = 0,
    lastTime = Infinity,
    direction = 0,
    observer,
    root,
    revision = 0,
    clicked = false;
  const check = () => {
    ctx.throwIfCancelled();
    if (!a.isSameConversation(route)) throw Error('Conversation changed');
  };
  const emit = (state, visible = 0) =>
    progress?.({ state, visible, discovered: Math.max(visible, seen.size) });
  const score = (t) => (a.target ? Math.abs(t - a.target) : t);
  try {
    for (let pass = 0; pass < 100000; pass++) {
      check();
      const ui = a.document ? inspect(a, word) : (a.inspect?.() ?? {});
      if (ui.root !== root) {
        observer?.disconnect();
        root = ui.root;
        confirm = 0;
        if (root && a.window.MutationObserver) {
          observer = new a.window.MutationObserver(() => revision++);
          observer.observe(root, { childList: true, subtree: true, characterData: true });
        }
      }
      const rows = ui.missing ? [] : a.resultRows(word);
      const pane = rows.length ? a.resultPane(rows.at(-1)) : null;
      let changed = false;
      if (!ui.busy && !ui.missing) {
        for (const row of rows) {
          const fingerprint = a.rowFingerprint(row),
            t = a.rowEvidence(row)?.timestamp;
          if (!seen.has(fingerprint)) {
            seen.add(fingerprint);
            changed = true;
          }
          if (Number.isFinite(t) && (!best || score(t) < score(best.time)))
            best = { time: t, offset: pane?.scrollTop ?? 0, fingerprint };
        }
        if (rows.length && changed) emit('RESULTS_AVAILABLE', rows.length);
        if (rows.length) emit('READING_RESULTS', rows.length);
      }
      if (changed) emit('VERIFYING_PROGRESS', rows.length);
      const sig = [
        ui.index,
        ui.total,
        ui.busy,
        ui.zero,
        ui.end,
        pane?.scrollTop,
        pane?.scrollHeight,
        rows.length,
        revision,
      ].join('|');
      const stable = sig === prior && !changed;
      prior = sig;
      idle = changed ? 0 : idle + 1;
      if (idle > 65 || seen.size > 200000) break;
      if (ui.busy || ui.missing) {
        emit('WAITING_FOR_MUTATION');
        confirm = 0;
      } else if (!rows.length && ui.zero && !seen.size) {
        if (++confirm >= 3 && stable) {
          a.lastLoadStatus = 'NO_RESULTS';
          emit('NO_RESULTS');
          return [];
        }
      } else if (!rows.length && ui.older && ui.index > 0 && ui.index <= ui.total) {
        const match = a
          .visibleTimestampEvidence(word)
          .find((x) => x.exactMatch && x.evidence.precision >= 3);
        if (match && stable && (!clicked || ui.index !== previousIndex)) {
          const time = match.evidence.timestamp;
          if (previousIndex) {
            const delta = ui.index - previousIndex;
            if (Math.abs(delta) !== 1 || (direction && direction !== delta) || time > lastTime) break;
            direction = delta;
          }
          previousIndex = ui.index;
          lastTime = time;
          clicked = false;
          const fingerprint = 'position:' + ui.index + ':' + time;
          if (visited.has(ui.index)) break;
          visited.add(ui.index);
          seen.add(fingerprint);
          idle = 0;
          if (!best || score(time) <= score(best.time))
            best = { time, fingerprint, nav: true, evidence: match.evidence };
          if (disabled(ui.older) || visited.size === ui.total) {
            if (visited.size === ui.total) {
              a.lastLoadStatus = 'EXHAUSTED';
              return [best];
            }
            break;
          }
          check();
          ui.older.click();
          clicked = true;
        }
      } else if (rows.length) {
        const atEnd = !pane || pane.scrollTop + pane.clientHeight >= pane.scrollHeight - 2;
        const proved =
          ui.total > 0
            ? (rows.length === ui.total && new Set(rows).size === rows.length) || seen.size === ui.total
            : ui.end || disabled(ui.older);
        if (atEnd && proved && stable) {
          emit('VERIFYING_EXHAUSTION');
          confirm++;
          if (confirm >= 3) {
            a.lastLoadStatus = 'EXHAUSTED';
            break;
          }
        } else confirm = 0;
        if (!atEnd && !ui.busy) {
          check();
          emit('LOADING_OLDER_RESULTS');
          pane.scrollTop = Math.min(
            pane.scrollHeight,
            pane.scrollTop + Math.max(1, pane.clientHeight * 0.75),
          );
          if (!stable) idle = 0;
        }
      } else {
        confirm = 0;
        emit('WAITING_FOR_INITIAL_RESULTS');
      }
      await ctx.wait(Math.min(1200, 200 + idle * 65));
    }
    check();
    const rows = a.resultRows(word);
    if (!best || rows.some((r) => a.rowFingerprint(r) === best.fingerprint)) return rows;
    const pane = rows.length && a.resultPane(rows.at(-1));
    if (pane) {
      pane.scrollTop = best.offset;
      for (let i = 0; i < 10; i++) {
        await ctx.wait(250);
        check();
        const current = a.resultRows(word);
        if (current.some((r) => a.rowFingerprint(r) === best.fingerprint)) return current;
      }
    }
    a.lastLoadStatus = 'STALLED';
    return [];
  } finally {
    observer?.disconnect();
    if (a.lastLoadStatus === 'STALLED') saved.best = best;
    else a.pending = null;
  }
}
