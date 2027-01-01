// Runs in a dedicated Web Worker. Heartbeats never leave this tab.
const build = new URL(self.location.href).searchParams.get('build');
const timeout = 10_000;
const faultWindow = 3000;
const seen = new Set();
let sent = 0;
let timer, lastCheck, lastPulse, lastFrame, frame, stalledAt;
let context, lastFault, frameFault, stallContext;

function report(kind, reason, gap, fields) {
  if (sent >= 10) return;
  sent++;
  const seconds = ms => Math.min(86400, Math.floor(ms / 1000));
  fetch('/play/diagnostics', {
    method: 'POST', mode: 'same-origin', credentials: 'omit', redirect: 'error',
    referrerPolicy: 'origin', keepalive: true,
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ build, kind, reason, uptime: seconds(performance.now()), gap: seconds(gap), ...fields }),
  }).catch(() => {}); // Never retry or block gameplay on a failed upload.
}

function check() {
  const now = performance.now();
  // Sleep or tab suspension can also stop this timer. Allow a fresh full interval.
  if (now - lastCheck > 4000) {
    lastPulse = lastFrame = now;
    lastFault = frameFault = undefined;
  }
  lastCheck = now;
  if (stalledAt !== undefined) return;
  const blocked = now - lastPulse >= timeout;
  if (!blocked && (now - lastPulse >= 3000 || now - lastFrame < timeout)) return;
  stalledAt = blocked ? lastPulse : lastFrame;
  stallContext = { ...context };
  // Correlate only within this tab and near the last working heartbeat.
  const fault = blocked ? lastFault : frameFault;
  if (fault && Math.abs(fault.at - stalledAt) <= faultWindow)
    stallContext.relatedStackId = fault.stackId;
  report(blocked ? 'main_stall' : 'game_stall', 'other', now - stalledAt, stallContext);
}

self.onmessage = ({ data }) => {
  if (data.type === 'pause') {
    clearInterval(timer);
    timer = stalledAt = lastFault = frameFault = stallContext = undefined;
  } else if (data.type === 'pulse') {
    const now = performance.now();
    if (timer === undefined) {
      lastCheck = lastFrame = now;
      timer = setInterval(check, 1000);
    }
    lastPulse = now;
    context = data.context;
    // A missing C# signal (e.g. an older cached assembly) only disables game_stall.
    if (!Number.isFinite(data.frame) || data.frame !== frame) {
      if (stalledAt !== undefined) {
        report('resumed', 'other', now - stalledAt, stallContext);
        stalledAt = lastFault = stallContext = undefined;
      }
      lastFrame = now;
      frameFault = lastFault;
      frame = data.frame;
    }
  } else if (data.type === 'fault') {
    // A broken render loop can repeat one error every frame. Different sites
    // with the same broad reason must still be distinguishable.
    const details = data.details;
    const key = [data.kind, data.reason, details?.exception, details?.stackId].join(':');
    const duplicate = seen.has(key);
    if (!duplicate && seen.size >= 5) return;
    if (timer !== undefined && details?.stackId && data.context) {
      context = data.context;
      lastFault = { at: performance.now(), stackId: details.stackId };
      // JS can keep throwing long after Godot's last frame. Keep the first
      // error after that frame instead of overwriting it during the timeout.
      if (!frameFault || frameFault.at < lastFrame) frameFault = lastFault;
    }
    if (duplicate) return;
    seen.add(key);
    report(data.kind, data.reason, 0, { ...data.context, ...details });
  }
};
