// Runs in a dedicated Web Worker. Heartbeats never leave this tab.
const build = new URL(self.location.href).searchParams.get('build');
const timeout = 10_000;
const seen = new Set();
let sent = 0;
let timer, lastCheck, lastPulse, lastFrame, frame, stalledAt;

function report(kind, reason = 'other', gap = 0) {
  if (sent >= 10) return;
  sent++;
  const seconds = ms => Math.min(86400, Math.floor(ms / 1000));
  fetch('/play/diagnostics', {
    method: 'POST', mode: 'same-origin', credentials: 'omit', redirect: 'error',
    referrerPolicy: 'origin', keepalive: true,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ build, kind, reason, uptime: seconds(performance.now()), gap: seconds(gap) }),
  }).catch(() => {}); // Never retry or block gameplay on a failed upload.
}

function check() {
  const now = performance.now();
  // Sleep or tab suspension can also stop this timer. Allow a fresh full interval.
  if (now - lastCheck > 4000) lastPulse = lastFrame = now;
  lastCheck = now;
  if (stalledAt !== undefined) return;
  if (now - lastPulse >= timeout) {
    stalledAt = lastPulse;
    report('main_stall', 'other', now - lastPulse);
  } else if (now - lastPulse < 3000 && now - lastFrame >= timeout) {
    stalledAt = lastFrame;
    report('game_stall', 'other', now - lastFrame);
  }
}

self.onmessage = ({ data }) => {
  if (data.type === 'pause') {
    clearInterval(timer);
    timer = stalledAt = undefined;
  } else if (data.type === 'pulse') {
    const now = performance.now();
    if (timer === undefined) {
      lastCheck = lastFrame = now;
      timer = setInterval(check, 1000);
    }
    lastPulse = now;
    // A missing C# signal (e.g. an older cached assembly) only disables game_stall.
    if (!Number.isFinite(data.frame) || data.frame !== frame) {
      if (stalledAt !== undefined) report('resumed', 'other', now - stalledAt);
      stalledAt = undefined;
      lastFrame = now;
      frame = data.frame;
    }
  } else if (data.type === 'fault') {
    // A broken render loop can repeat the same error on every frame.
    const key = data.kind + ':' + data.reason;
    if (seen.has(key) || seen.size >= 5) return;
    seen.add(key);
    report(data.kind, data.reason);
  }
};
