import { createSearchPlan, SEARCH_MODES } from '../shared/config.js';
import { CandidateStore } from '../core/candidates.js';
import { RunCancelledError, RunContext } from '../core/cancellation.js';
import { StateMachine, STATES } from '../core/state-machine.js';
import { classifyHistoryBoundary, HISTORY_RESULT } from '../core/history-detector.js';
import { getCheckpoint, clearCheckpoint, saveCheckpoint } from '../storage/storage-manager.js';

export class FirstChatRunner {
  constructor(adapter, options = {}, onUpdate = () => {}) {
    this.adapter = adapter;
    this.options = options;
    this.onUpdate = onUpdate;
    this.context = null;
    this.machine = null;
    this.candidates = null;
    this.jumpRequested = false;
    this.pendingKeywordAction = null;
    this.skipped = new Set();
  }
  update(payload) {
    this.onUpdate({
      ...payload,
      candidates: this.candidates?.size || 0,
      state: payload.state || this.machine?.state,
    });
  }
  pause() {
    if (
      this.pendingKeywordAction ||
      !this.context ||
      this.machine?.isTerminal() ||
      this.machine?.isPaused()
    )
      return;
    this.context.pause();
    this.machine.pause();
    this.update({ status: 'Paused safely.' });
  }
  resume() {
    if (!this.context || !this.machine?.isPaused()) return;
    this.context.resume();
    this.machine.resume();
    this.update({ status: 'Resumed.' });
  }
  stop() {
    this.context?.cancel('Stopped by the user.');
  }
  retry() {
    this.pendingKeywordAction?.('retry');
  }
  skip() {
    this.pendingKeywordAction?.('skip');
  }
  waitForKeywordAction(context) {
    return new Promise((resolve, reject) => {
      const abort = () => {
        this.pendingKeywordAction = null;
        reject(new RunCancelledError('Stopped while a keyword was stalled.'));
      };
      this.pendingKeywordAction = (action) => {
        context.signal.removeEventListener('abort', abort);
        this.pendingKeywordAction = null;
        resolve(action);
      };
      context.signal.addEventListener('abort', abort, { once: true });
    });
  }
  requestJump() {
    this.jumpRequested = true;
    this.update({ status: 'Will jump to the best verified result after the current search.' });
  }
  async checkpoint(value, conversationKey) {
    try {
      await saveCheckpoint({ conversationKey, ...value }, this.options);
    } catch {
      this.update({ status: 'Progress is continuing without a saved checkpoint.' });
    }
  }
  async run() {
    const runId = globalThis.crypto?.randomUUID?.() || `${Date.now()}-${Math.random()}`;
    this.context = new RunContext(runId);
    this.candidates = new CandidateStore();
    this.machine = new StateMachine((event) => this.update(event));
    const conversationKey = this.adapter.currentConversationKey();
    const plan = createSearchPlan(
      this.options.searchMode || SEARCH_MODES.EXHAUSTIVE,
      this.options.customKeywords || [],
      this.options.enabledCategories || [],
      this.options.disabledKeywords || [],
    );
    this.target =
      this.options.searchMode === SEARCH_MODES.TARGET_DATE && this.options.targetDate
        ? +new Date(this.options.targetDate + 'T00:00:00')
        : null;
    this.key = conversationKey;
    this.adapter.target = this.target;
    const ctx = this.context;
    const guard = ctx.throwIfCancelled.bind(ctx);
    ctx.throwIfCancelled = () => {
      guard();
      if (!this.adapter.isSameConversation(conversationKey))
        throw new RunCancelledError('Conversation changed');
    };
    const wait = ctx.wait.bind(ctx);
    ctx.wait = async (ms) => {
      await wait(ms);
      for (
        let n = 0;
        this.adapter.window?.navigator?.onLine === false;
        n++
      ) {
        if (n >= 240) throw Error('Tab or network unavailable');
        this.update({ status: 'Waiting for visible tab and connection' });
        await wait(500);
      }
      ctx.throwIfCancelled();
    };
    try {
      this.machine.transition(STATES.INITIALIZING);
      this.update({ status: 'Preparing FirstChat', total: plan.length, completed: 0 });
      this.machine.transition(STATES.DETECTING_CONVERSATION);
      await ctx.wait(0);
      if (this.options.searchMode === SEARCH_MODES.TARGET_DATE && !this.target)
        throw Error('Choose a target date in Settings.');
      if (!conversationKey || !this.adapter.transcript())
        throw new Error('Open a full Messenger conversation before starting FirstChat.');
      this.machine.transition(STATES.PREPARING_SEARCH);
      if (!(await this.adapter.prepareSearch(this.context, conversationKey)))
        throw new Error('Conversation search is unavailable in this Messenger layout.');
      let completed = 0;
      let bestTime = Number.POSITIVE_INFINITY;
      let bestIndex = -1;
      const saved = this.options.autoResume ? await getCheckpoint(conversationKey, this.options) : null;
      let incomplete = !!saved;
      const remember = async (index) =>
        this.checkpoint(
          {
            completed,
            bestIndex,
            bestTime: Number.isFinite(bestTime) ? bestTime : null,
            pendingKeywordIndex: index,
            skipped: this.skipped.size,
            candidates: this.candidates
              .ranked()
              .map((c) => ({ index: c.planIndex, time: c.evidence.timestamp })),
          },
          conversationKey,
        );
      if (saved) {
        completed = saved.completed;
        for (let n = 0; n < saved.skipped; n++) this.skipped.add(-n - 1);
        for (const c of saved.candidates)
          this.candidates.add({
            fingerprint: 'resume:' + c.index,
            needsRestore: true,
            keyword: plan[c.index].value,
            planIndex: c.index,
            evidence: { timestamp: c.time, precision: 3, confidence: 'VERIFIED_DATE' },
          });
        bestIndex = saved.bestIndex ?? -1;
        bestTime = saved.bestTime ?? Infinity;
      }
      if (!plan.length) throw Error('Enable at least one keyword.');
      if (saved?.pendingKeywordIndex === plan.length) this.machine.transition(STATES.SEARCHING);
      for (let index = saved?.pendingKeywordIndex ?? 0; index < plan.length; index += 1) {
        await ctx.wait(0);
        const item = plan[index];
        await remember(index);
        await ctx.wait(0);
        this.context.throwIfCancelled();
        if (!this.adapter.isSameConversation(conversationKey))
          throw new Error('Conversation changed; FirstChat stopped to protect the current chat.');
        this.machine.transition(STATES.SEARCHING);
        this.update({
          state: 'ENTERING_KEYWORD',
          status: `Searching: ${item.value}`,
          keyword: item.value,
          total: plan.length,
          completed,
          heuristic: this.options.searchMode === SEARCH_MODES.SMART,
        });
        if (!this.adapter.findSearchInput()) await this.adapter.prepareSearch(ctx, conversationKey);
        const field = this.adapter.findSearchInput();
        if (!field) throw new Error('Conversation search field was closed.');
        if (field.value) {
          this.adapter.setSearchValue(field, '', ctx, conversationKey);
          await ctx.wait(200);
        }
        this.adapter.setSearchValue(
          this.adapter.findSearchInput(),
          item.value,
          this.context,
          conversationKey,
        );
        this.machine.transition(STATES.LOADING_RESULTS);
        let rows;
        let keywordStatus;
        while (true) {
          rows = await this.adapter.loadResults(item.value, this.context, (progress) =>
            this.update({
              state: progress.state || 'WAITING_FOR_INITIAL_RESULTS',
              status: `Loading results: ${item.value}`,
              keyword: item.value,
              total: plan.length,
              completed,
              results: progress.discovered,
            }),
          );
          keywordStatus = this.adapter.lastLoadStatus || 'STALLED';
          if (keywordStatus === 'EXHAUSTED' || keywordStatus === 'NO_RESULTS') break;
          this.machine.transition(STATES.STALLED);
          ctx.throwIfCancelled();
          const decision = this.waitForKeywordAction(ctx);
          this.update({
            state: 'STALLED',
            status: `Cannot verify whether older ${item.value} results remain. Retry, Skip keyword, or Stop.`,
            keyword: item.value,
            completed,
            total: plan.length,
            pendingKeywordIndex: index,
            controls: ['retry', 'skip', 'stop'],
          });
          const action = await decision;
          await ctx.wait(0);
          this.context.throwIfCancelled();
          if (action === 'skip') {
            this.adapter.pending = null;
            this.skipped.add(index);
            keywordStatus = 'SKIPPED';
            break;
          }
          this.machine.transition(STATES.SEARCHING);
          if (!(await this.adapter.prepareSearch(ctx, conversationKey)))
            throw Error('Search unavailable');
          const retryField = this.adapter.findSearchInput();
          if (retryField.value !== item.value)
            this.adapter.setSearchValue(retryField, item.value, ctx, conversationKey);
          this.update({
            status: `Retrying: ${item.value}`,
            state: 'RETRYING',
            keyword: item.value,
            completed,
            total: plan.length,
          });
          this.machine.transition(STATES.LOADING_RESULTS);
        }
        this.machine.transition(STATES.VALIDATING_RESULTS);
        if (keywordStatus === 'SKIPPED') {
          await remember(index + 1);
          this.update({ skipped: this.skipped.size });
          continue;
        }
        this.update({ state: keywordStatus === 'EXHAUSTED' ? 'KEYWORD_EXHAUSTED' : 'NO_RESULTS' });
        const first = this.adapter.chooseOldestVisibleRow(rows);
        const initial = first && this.adapter.rowEvidence?.(first);
        const possible = rows.filter((row) => {
          const e = this.adapter.rowEvidence?.(row);
          return (
            row === first || !initial || !e || e.lowerBound == null || e.lowerBound <= initial.upperBound
          );
        });
        if (keywordStatus === 'EXHAUSTED' && !possible.length) incomplete = true;
        let matched = null;
        for (const row of possible) {
          this.machine.transition(STATES.VERIFYING_JUMP);
          const hit = await this.adapter.jumpToRow(item.value, row, ctx, undefined, conversationKey);
          if (!hit?.evidence?.timestamp) {
            incomplete = true;
            continue;
          }
          const score = (t) => (this.target ? Math.abs(t - this.target) : t);
          if (!matched || score(hit.evidence.timestamp) < score(matched.evidence.timestamp))
            matched = hit;
        }
        if (matched) this.candidates.add({ ...matched, keyword: item.value, planIndex: index });
        completed += 1;
        this.update({ completed, total: plan.length, earliest: this.candidates.best()?.evidence });
        const best = this.candidates.best();
        if (best?.evidence?.timestamp < bestTime) {
          bestTime = best.evidence.timestamp;
          bestIndex = best.planIndex;
        }
        await remember(index + 1);
      }
      await ctx.wait(0);
      const candidates = this.candidates
        .ranked()
        .sort((a, b) => a.evidence.timestamp - b.evidence.timestamp);
      if (this.target)
        candidates.sort(
          (a, b) =>
            Math.abs(a.evidence.timestamp - this.target) - Math.abs(b.evidence.timestamp - this.target),
        );
      if (!candidates.length) {
        this.machine.transition(STATES.FAILED);
        return {
          category: HISTORY_RESULT.HISTORY_UNAVAILABLE,
          message: 'No usable dated search result was verified.',
        };
      }
      this.machine.transition(STATES.RANKING);
      let verified = null;
      for (const candidate of candidates) {
        this.context.throwIfCancelled();
        await ctx.wait(0);
        if (!(await this.adapter.prepareSearch(ctx, conversationKey))) break;
        this.adapter.setSearchValue(
          this.adapter.findSearchInput(),
          candidate.keyword,
          ctx,
          conversationKey,
        );
        const rows = await this.adapter.loadResults(candidate.keyword, this.context);
        if (this.adapter.lastLoadStatus !== 'EXHAUSTED') {
          incomplete = true;
          continue;
        }
        const row = candidate.needsRestore
          ? this.adapter.chooseOldestVisibleRow(rows)
          : rows.find((item) => this.adapter.rowFingerprint(item) === candidate.fingerprint);
        if (!row) continue;
        this.machine.transition(STATES.VERIFYING_JUMP);
        const hit = await this.adapter.jumpToRow(
          candidate.keyword,
          row,
          this.context,
          candidate.evidence,
          conversationKey,
        );
        if (hit) {
          candidate.evidence = hit.evidence;
          verified = candidate;
          break;
        }
        this.machine.transition(STATES.RANKING);
      }
      if (!verified) {
        this.machine.transition(STATES.FAILED);
        return {
          category: HISTORY_RESULT.HISTORY_UNAVAILABLE,
          message: 'A search result was found but could not be safely revalidated.',
        };
      }
      await this.adapter.closeSearch?.(ctx, conversationKey);
      this.machine.transition(STATES.SCROLLING);
      const result = await this.scrollToBoundary(verified.evidence);
      if (
        result.category === HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY ||
        result.category === 'TARGET_REACHED'
      )
        try {
          await clearCheckpoint(conversationKey);
        } catch {
          /* a completed run remains valid if local cleanup fails */
        }
      if (incomplete || this.skipped.size || verified !== candidates[0])
        return {
          ...result,
          category: 'PARTIAL_RESULT',
          message: 'Partial search. Some results were skipped or could not be verified.',
        };
      return {
        ...result,
        category:
          {
            BEGINNING_OF_AVAILABLE_HISTORY: 'EARLIEST_ACCESSIBLE_MESSAGE',
            POSSIBLE_BEGINNING: 'PARTIAL_RESULT',
            INCOMPLETE_HISTORY: 'HISTORY_UNAVAILABLE',
            NAVIGATION_STALLED: 'HISTORY_LOADING_STALLED',
          }[result.category] || result.category,
      };
    } catch (error) {
      if (error instanceof RunCancelledError) {
        if (!this.machine.isTerminal()) this.machine.transition(STATES.CANCELLED);
        return { category: HISTORY_RESULT.CANCELLED, message: 'Stopped safely.' };
      }
      if (!this.machine.isTerminal()) this.machine.transition(STATES.FAILED);
      return {
        category: HISTORY_RESULT.ERROR,
        message: error?.message || 'FirstChat could not continue safely.',
      };
    }
  }
  async scrollToBoundary(bestEvidence) {
    let container = this.adapter.messageScroller();
    if (!container) throw new Error('Message scrolling container was not found.');
    let prior = '';
    let stable = 0;
    let busy = false;
    let delay = 450;
    for (let step = 0; !this.context.signal.aborted; step += 1) {
      await this.context.wait(0);
      container = this.adapter.messageScroller();
      if (!container || container.isConnected === false) {
        if(++stable>=20)throw Error('Transcript unavailable');
        await this.context.wait(800);
        continue;
      }
      if (this.target) {
        const visible = this.adapter.visibleTimestampEvidence().map((x) => x.evidence);
        const reached = visible.find(
          (e) => new Date(e.timestamp).toDateString() === new Date(this.target).toDateString(),
        );
        if (reached) {
          this.machine.transition(STATES.COMPLETED);
          return { category: 'TARGET_REACHED', message: 'Requested day visible.', evidence: reached };
        }
      }
      const style = this.adapter.window?.getComputedStyle?.(container) ||
        globalThis.getComputedStyle?.(container) || { flexDirection: 'column' };
      const top =
        style.flexDirection === 'column-reverse' ? container.clientHeight - container.scrollHeight : 0;
      if (!busy) {
        if (this.target) {
          const visible = this.adapter.visibleTimestampEvidence();
          if (!visible.length) throw Error('No visible timestamp to determine direction');
          const forward = visible.every((x) => x.evidence.timestamp < this.target);
          container.scrollTop += container.clientHeight * 0.75 * (forward ? 1 : -1);
        } else if (Math.abs(container.scrollTop - top) > 2) container.scrollTop = top;
      }
      await this.context.wait(delay);
      if (container.isConnected === false || container !== this.adapter.messageScroller()) {
        stable = 0;
        continue;
      }
      this.machine.transition(STATES.VERIFYING_HISTORY);
      const sample = this.adapter.sampleHistory(container);
      if (sample.restricted) {
        this.machine.transition(STATES.INCOMPLETE_HISTORY);
        return {
          category: 'HISTORY_UNAVAILABLE',
          message: 'Messenger indicates restricted or unsynchronized history.',
          evidence: bestEvidence,
        };
      }
      if (sample.earliestTimestamp?.timestamp < bestEvidence.timestamp)
        bestEvidence = sample.earliestTimestamp;
      busy = !sample.noLoading;
      delay = busy ? Math.min(delay * 1.5, 2000) : Math.max(350, delay * 0.85);
      const signature = `${Math.round(container.scrollTop)}|${container.scrollHeight}|${sample.earliestTimestamp?.timestamp || ''}|${sample.atBoundary}|${sample.noLoading}`;
      stable = signature === prior ? stable + 1 : 0;
      prior = signature;
      this.update({
        status: 'Loading earlier messages',
        steps: step + 1,
        earliest: sample.earliestTimestamp,
        total: 0,
        completed: 0,
      });
      if (stable === 5 && !busy && !this.target && container.scrollHeight > container.clientHeight) {
        container.scrollTop = top + Math.min(160, container.clientHeight * 0.3);
        await this.context.wait(300);
      }
      if (stable >= (busy ? 15 : 10)) {
        const classification = classifyHistoryBoundary({
          ...sample,
          stable: true,
          expectedEarlierTimestamp: this.target
            ? Math.min(new Date(this.target).setHours(23, 59, 59, 999), bestEvidence.timestamp)
            : bestEvidence?.timestamp,
        });
        this.machine.transition(
          classification.category === HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY
            ? STATES.COMPLETED
            : STATES.INCOMPLETE_HISTORY,
        );
        return {
          category: classification.category,
          confidence: classification.confidence,
          evidence: sample.earliestTimestamp || null,
          message:
            classification.category === HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY
              ? 'Reached the beginning of history available in this browser.'
              : 'Earlier history could not be fully verified.',
        };
      }
      this.machine.transition(STATES.SCROLLING);
      if (!busy && !this.target && stable > 0 && step > 0 && step % 20 === 0) {
        container.scrollTop = top + Math.min(240, container.clientHeight / 2);
        await this.context.wait(220);
      }
    }
    this.machine.transition(STATES.INCOMPLETE_HISTORY);
    return {
      category: HISTORY_RESULT.HISTORY_LOADING_STALLED,
      message: 'Scrolling stopped at the safety limit without enough boundary evidence.',
    };
  }
}
