export class RunCancelledError extends Error {
  constructor(reason = 'cancelled') {
    super(reason);
    this.name = 'RunCancelledError';
  }
}
const abortedError = (signal) => new RunCancelledError(String(signal.reason || 'cancelled'));

export class RunContext {
  constructor(runId) {
    this.runId = runId;
    this.controller = new AbortController();
    this.paused = false;
    this.pauseWaiters = new Set();
  }
  get signal() {
    return this.controller.signal;
  }
  cancel(reason = 'cancelled') {
    if (!this.signal.aborted) this.controller.abort(reason);
    this.resume();
  }
  throwIfCancelled() {
    if (this.signal.aborted) throw abortedError(this.signal);
  }
  pause() {
    this.throwIfCancelled();
    this.paused = true;
  }
  resume() {
    this.paused = false;
    for (const resolve of this.pauseWaiters) resolve();
    this.pauseWaiters.clear();
  }
  async waitUntilResumed() {
    while (this.paused) {
      await new Promise((resolve, reject) => {
        const done = () => {
          this.pauseWaiters.delete(done);
          this.signal.removeEventListener('abort', abort);
          resolve();
        };
        const abort = () => {
          this.pauseWaiters.delete(done);
          reject(abortedError(this.signal));
        };
        this.pauseWaiters.add(done);
        this.signal.addEventListener('abort', abort, { once: true });
      });
      this.throwIfCancelled();
    }
  }
  async wait(milliseconds) {
    this.throwIfCancelled();
    await this.waitUntilResumed();
    await new Promise((resolve, reject) => {
      const done = () => {
        this.signal.removeEventListener('abort', abort);
        resolve();
      };
      const timer = setTimeout(done, milliseconds);
      const abort = () => {
        clearTimeout(timer);
        reject(abortedError(this.signal));
      };
      this.signal.addEventListener('abort', abort, { once: true });
    });
    this.throwIfCancelled();
    await this.waitUntilResumed();
  }
  async race(task, timeoutMs, message = 'Operation timed out.') {
    this.throwIfCancelled();
    let timer;
    try {
      return await Promise.race([
        Promise.resolve().then(task),
        new Promise((_, reject) => {
          timer = setTimeout(() => reject(new Error(message)), timeoutMs);
        }),
      ]);
    } finally {
      clearTimeout(timer);
    }
  }
}
