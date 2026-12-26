// A local match owns one worker and has at most one outstanding decision.
// Resolve it on every exit path so the game can fall back to its local bot.
globalThis.prismBot = {
  open(seed, difficulty, bundle, rules) {
    const worker = new Worker('ai/worker.js', { type: 'module' });
    const match = { worker };
    worker.onerror = worker.onmessageerror = event => {
      event.preventDefault();
      prismBot.close(match);
    };
    worker.onmessage = ({ data }) => {
      if (typeof data !== 'string') return prismBot.close(match);
      clearTimeout(match.timeout);
      match.resolve?.(data);
      match.resolve = null;
    };
    worker.postMessage({ seed, difficulty, bundle, rules });
    return match;
  },
  async think(match, view, legal) {
    if (!match.worker) return null;
    return new Promise(resolve => {
      match.resolve = resolve;
      match.timeout = setTimeout(() => prismBot.close(match), 15000);
      try { match.worker.postMessage({ view, legal }); }
      catch { prismBot.close(match); }
    });
  },
  close(match) {
    match.worker?.terminate();
    match.worker = null;
    clearTimeout(match.timeout);
    match.resolve?.(null);
    match.resolve = null;
  },
};
