import { strict as assert } from 'node:assert';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';
import worker from '../web/worker.mjs';
import { describeFault, gameContext } from '../web/wwwroot/diagnostic-details.mjs';

const origin = 'https://playprismfront.com';
const build = 'abc123456789';
const sample = { build, kind: 'main_stall', reason: 'other', uptime: 42, gap: 10 };
const script = readFileSync(new URL('../web/wwwroot/diagnostics.js', import.meta.url), 'utf8');
const context = { mode: 'puzzle', phase: 'actions' };
const site = { filename: origin + '/play/godot.js?private=token#fragment', lineno: 42, colno: 9 };

function fault(stack) {
  const error = new TypeError('private');
  error.stack = stack;
  return describeFault(error, undefined, origin);
}

test('only known game locations contribute to a stable, bounded stack fingerprint', () => {
  const native = origin + '/play/_framework/dotnet.native.js';
  const chrome = fault([
    'TypeError: private', '    at private (chrome-extension://private/test.js:1:2)',
    '    at draw (' + native + '?private=secret:8374:13)',
    '    at wasm://wasm/0c1f74ba:wasm-function[136985]:0x1f6daf6',
  ].join('\n'));
  assert.match(chrome.stackId, /^[a-f0-9]{16}$/);
  assert.deepEqual(chrome, {
    exception: 'TypeError', script: '_framework/dotnet.native.js', line: 8374, column: 13,
    stackId: chrome.stackId, wasmFunction: 136985, wasmOffset: 0x1f6daf6,
  });
  const firefox = 'different@' + native + ':8374:13\n@' + origin + '/play/godot.wasm:wasm-function[136985]:0x1f6daf6';
  assert.deepEqual(fault(firefox), chrome);
  const rethrown = new TypeError();
  rethrown.stack = firefox;
  assert.deepEqual(describeFault(rethrown, { filename: native, lineno: 56, colno: 3 }, origin), chrome);
  assert.notEqual(fault(firefox.replace('8374', '8375')).stackId, chrome.stackId);
  assert.notEqual(fault(firefox.replace('136985', '136986')).stackId, chrome.stackId);
  assert.equal(fault(firefox + ('\nat ' + native + ':1:1').repeat(6)).stackId,
    fault(firefox + ('\nat ' + native + ':1:1').repeat(6) + '\nat ' + native + ':1:2').stackId);
  for (const url of [origin + '.example/play/godot.js', origin + '/play/secret.js',
    origin + '/playXgodot.js', 'https://example.com/play/godot.js', 'blob:private']) {
    assert.deepEqual(fault('at ' + url + ':2:9\nat ' + url + ':wasm-function[2]:0x42'), {
      exception: 'TypeError', script: 'unknown', line: 0, column: 0, stackId: '', wasmFunction: null, wasmOffset: null,
    });
  }
});

test('ErrorEvent coordinates survive inaccessible stacks and untrusted names', () => {
  const error = new Error('private');
  error.name = 'private';
  Object.defineProperty(error, 'stack', { get() { throw Error('private'); } });
  const info = describeFault(error, site, origin);
  assert.match(info.stackId, /^[a-f0-9]{16}$/);
  assert.deepEqual(info, {
    exception: 'Error', script: 'godot.js', line: 42, column: 9, stackId: info.stackId,
    wasmFunction: null, wasmOffset: null,
  });
  assert.equal(info.stackId, fault('at ' + origin + '/play/godot.js:42:9').stackId);
  const inline = describeFault('private', { filename: origin + '/play/?private', lineno: -1, colno: 1e11 }, origin);
  assert.deepEqual(inline, {
    exception: 'string', script: 'index.html', line: 0, column: 0, stackId: '', wasmFunction: null, wasmOffset: null,
  });
  assert.equal(describeFault({ name: 'Error', stack: 'private' }, null, origin).exception, 'object');
  assert.equal(describeFault(new WebAssembly.RuntimeError(), null, origin).exception, 'RuntimeError');
  assert.deepEqual(gameContext('private', ['combat']), { mode: 'unknown', phase: 'unknown' });
  assert.deepEqual(gameContext('puzzle', 'actions'), context);
});

function watchdog() {
  let now = 0, check;
  const events = [];
  const self = { location: { href: origin + '/play/diagnostics.js?build=' + build } };
  vm.runInNewContext(script, {
    self, URL, performance: { now: () => now },
    setInterval(callback, ms) { assert.equal(ms, 1000); check = callback; return 1; },
    clearInterval() { check = undefined; },
    fetch(url, init) {
      assert.equal(url, '/play/diagnostics');
      assert.equal(init.credentials, 'omit');
      assert.equal(init.mode, 'same-origin');
      assert.equal(init.referrerPolicy, 'origin');
      events.push(JSON.parse(init.body));
      return Promise.reject(new Error('offline'));
    },
  });
  const send = data => self.onmessage({ data });
  return {
    events, send, pulse: (frame, context) => send({ type: 'pulse', frame, context }),
    tick(seconds) { for (let i = 0; i < seconds; i++) { now += 1000; check?.(); } },
    sleep() { now += 60000; check?.(); },
  };
}

test('no background, sleep or startup stalls, one main-thread stall and one recovery', () => {
  const w = watchdog();
  w.tick(20);
  w.pulse(1);
  w.sleep();
  w.tick(5);
  w.send({ type: 'pause' });
  w.tick(60);
  w.pulse(1);
  w.tick(9);
  assert.deepEqual(w.events, []);
  w.tick(12);
  w.pulse(2);
  w.pulse(3);
  assert.deepEqual(w.events, [
    { ...sample, uptime: 155 },
    { ...sample, kind: 'resumed', uptime: 166, gap: 21 },
  ]);
});

test('distinguishes live JS with stalled engine from a missing or changing signal', () => {
  const w = watchdog();
  for (let i = 0; i < 20; i++) { w.pulse(undefined); w.tick(1); }
  for (let i = 0; i < 20; i++) { w.pulse(i); w.tick(1); }
  assert.deepEqual(w.events, []);
  for (let i = 0; i < 14; i++) { w.pulse(20); w.tick(1); }
  w.pulse(21);
  assert.deepEqual(w.events, [
    { ...sample, kind: 'game_stall', uptime: 50 },
    { ...sample, kind: 'resumed', uptime: 54, gap: 14 },
  ]);
});

test('duplicates and network failures do not flood the endpoint', () => {
  const w = watchdog();
  for (let i = 0; i < 100; i++) w.send({ type: 'fault', kind: 'engine_error', reason: 'oom' });
  assert.deepEqual(w.events, [{ build, kind: 'engine_error', reason: 'oom', uptime: 0, gap: 0 }]);
  for (let i = 0; i < 20; i++) { w.pulse(i); w.tick(15); }
  assert.equal(w.events.length, 10);
});

test('a stall and recovery carry the nearby fault fingerprint and original stage', () => {
  const w = watchdog();
  const details = describeFault(new Error(), site, origin);
  const message = { type: 'fault', kind: 'js_error', reason: 'other', context, details };
  w.pulse(7, context);
  w.tick(1);
  w.send(message);
  w.send(message);
  for (let i = 0; i < 10; i++) { w.pulse(7, context); w.tick(1); }
  w.pulse(8, { mode: 'menu', phase: 'menu' });
  const related = { ...context, relatedStackId: details.stackId };
  assert.deepEqual(w.events, [
    { ...sample, kind: 'js_error', gap: 0, uptime: 1, ...context, ...details },
    { ...sample, kind: 'game_stall', uptime: 10, ...related },
    { ...sample, kind: 'resumed', uptime: 11, gap: 11, ...related },
  ]);
  w.tick(10);
  assert.equal(w.events.at(-1).relatedStackId, undefined);
});

test('deduplication retains distinct sites and never links stale or background faults', () => {
  for (const reset of ['pause', 'sleep', 'elapsed']) {
    const w = watchdog();
    w.pulse(1, context);
    for (let i = 1; i <= 7; i++) {
      const details = describeFault(new Error(), { ...site, lineno: i }, origin);
      w.send({ type: 'fault', kind: 'js_error', reason: 'other', context, details });
    }
    assert.equal(w.events.length, 5);
    assert.equal(new Set(w.events.map(ev => ev.stackId)).size, 5);
    if (reset === 'pause') w.send({ type: 'pause' });
    else if (reset === 'sleep') w.sleep();
    else w.tick(4);
    w.pulse(2, context);
    w.tick(10);
    assert.equal(w.events.at(-1).kind, 'main_stall');
    assert.equal(w.events.at(-1).relatedStackId, undefined);
  }
});

test('later errors during a frozen frame do not replace the fault at the start of the stall', () => {
  const w = watchdog();
  const details = describeFault(new Error(), site, origin);
  const message = { type: 'fault', kind: 'js_error', reason: 'other', context, details };
  w.pulse(1, context);
  w.send(message);
  for (let i = 0; i < 10; i++) {
    w.pulse(1, context);
    w.tick(1);
    if (i === 6) w.send({ ...message, details: { ...details, stackId: '0123456789abcdef' } });
  }
  assert.equal(w.events.at(-1).kind, 'game_stall');
  assert.equal(w.events.at(-1).relatedStackId, details.stackId);
});

function post(body, headers = {}, success = true) {
  return worker.fetch(new Request(origin + '/play/diagnostics', {
    method: 'POST',
    headers: {
      Origin: origin, 'Content-Type': 'application/json', 'CF-Connecting-IP': '192.0.2.1',
      'User-Agent': 'Android Chrome/130 private', Cookie: 'session=private', ...headers,
    },
    body: typeof body === 'string' ? body : JSON.stringify(body),
  }), { DIAGNOSTIC_LIMITER: { limit({ key }) {
    assert.equal(key, '192.0.2.1');
    return { success: typeof success === 'function' ? success() : success };
  } } });
}

test('only allowlisted fields and coarse browser categories can reach Workers Logs', async t => {
  const log = t.mock.method(console, 'log', () => {});
  assert.equal((await post(sample)).status, 204);
  assert.deepEqual(log.mock.calls[0].arguments, [{
    ...sample, message: 'prismfront.client main_stall', browser: 'chromium', platform: 'android',
  }]);
  for (const invalid of [
    'bad JSON', null, {}, { ...sample, stack: 'private' }, { ...sample, kind: 'private' },
    { ...sample, reason: 'private' }, { ...sample, uptime: -1 }, { ...sample, gap: 86401 },
    { ...sample, gap: '10' }, { ...sample, build: ['abc123456789'] }, { ...sample, build: 'bad' },
  ]) assert.equal((await post(invalid)).status, 400);
  assert.equal((await post('大'.repeat(171))).status, 413);
  assert.equal((await post(sample, { Origin: 'https://example.com' })).status, 403);
  assert.equal((await post(sample, { 'Sec-Fetch-Site': 'cross-site' })).status, 403);
  assert.equal((await post(sample, { 'Content-Type': 'text/plain' })).status, 415);
  assert.equal((await post(sample, {}, false)).status, 429);
  assert.equal((await worker.fetch(new Request(origin + '/play/diagnostics'), {})).status, 405);
  assert.equal(log.mock.callCount(), 1);
});

test('only game documents register the dedicated native crash endpoint', async () => {
  async function get(path, status = 200, type = 'text/html; charset=utf-8', method = 'GET') {
    const headers = { 'Content-Type': type, ETag: '"game"' };
    const body = status === 304 || method === 'HEAD' ? null : 'intact';
    return worker.fetch(new Request(origin + path, { method }), {
      ASSETS: { fetch: () => new Response(body, { status, headers }) },
    });
  }
  for (const response of [await get('/play'), await get('/play/?private'), await get('/play/index.html'),
    await get('/play/', 304), await get('/play/', 200, 'text/html', 'HEAD')]) {
    assert.equal(response.headers.get('Reporting-Endpoints'), 'crash-reporting="/play/diagnostics"');
    assert.equal(response.headers.get('ETag'), '"game"');
    if (response.body) assert.equal(await response.text(), 'intact');
  }
  for (const response of [await get('/'), await get('/play/bot.js'), await get('/play/', 404),
    await get('/play', 308), await get('/play/', 200, 'text/plain')]) {
    assert.equal(response.headers.has('Reporting-Endpoints'), false);
  }
});

test('native crash context uses the loaded module build and only bounded game state', async () => {
  const { prepareCrashReport } = await import('../web/wwwroot/diagnostic-details.mjs?build=' + build);
  assert.equal(await prepareCrashReport(undefined), undefined);
  const values = {};
  let initialized = false;
  const update = await prepareCrashReport({
    async initialize(size) { assert.equal(size, 1024); initialized = true; },
    set(key, value) { assert.ok(initialized); values[key] = value; },
  });
  update({ ...context, build: 'private', extra: 'private' });
  assert.match(values.uptime, /^\d{1,5}$/);
  assert.deepEqual(values, { build, ...context, uptime: values.uptime });
  update({ mode: ['pve'], phase: 'private' });
  assert.deepEqual(values, { build, mode: 'unknown', phase: 'unknown', uptime: values.uptime });
});

const nativeHeaders = { 'Content-Type': 'application/reports+json' };
const crash = {
  type: 'crash', url: origin + '/play/?private=token', age: 2401, user_agent: 'private',
  body: {
    is_top_level: true, visibility_state: 'visible', stack: 'private',
    crash_report_api: { build, ...context, uptime: '42', secret: 'private' },
  },
};

test('native crash batches log only same-origin game crashes, with optional reasons', async t => {
  const log = t.mock.method(console, 'log', () => {});
  const batch = [null, { ...crash, type: 'deprecation' }, { ...crash, url: 'invalid' },
    { ...crash, url: origin + '.example/play/' }, { ...crash, url: origin + '/' },
    { ...crash, body: { is_top_level: false } }, crash,
    { ...crash, body: { ...crash.body, reason: 'oom' } }];
  assert.equal((await post(batch, nativeHeaders)).status, 204);
  const expected = {
    message: 'prismfront.client tab_crash', kind: 'tab_crash', browser: 'chromium', platform: 'android',
    build, ...context, uptime: 42, visibility: 'visible', reportAge: 2,
  };
  assert.deepEqual(log.mock.calls.map(c => c.arguments[0]), [
    { ...expected, reason: 'unknown' }, { ...expected, reason: 'oom' },
  ]);
});

test('missing and untrusted native fields never turn into raw log data', async t => {
  const log = t.mock.method(console, 'log', () => {});
  const invalid = {
    reason: 'private', visibility_state: 'private',
    crash_report_api: { build: [build], mode: 'private', phase: ['boot'], uptime: '86401' },
  };
  assert.equal((await post([
    { ...crash, age: -1, body: invalid },
    { ...crash, age: '1000', body: { reason: 'unresponsive', visibility_state: 'hidden' } },
  ], nativeHeaders)).status, 204);
  const expected = {
    message: 'prismfront.client tab_crash', kind: 'tab_crash', browser: 'chromium', platform: 'android',
    build: 'unknown', mode: 'unknown', phase: 'unknown',
  };
  assert.deepEqual(log.mock.calls.map(c => c.arguments[0]), [
    { ...expected, reason: 'unknown', visibility: 'unknown' },
    { ...expected, reason: 'unresponsive', visibility: 'hidden' },
  ]);
});

test('native reports keep origin, size, event and per-log rate limits', async t => {
  const log = t.mock.method(console, 'log', () => {});
  assert.equal((await post({ ...sample, kind: 'tab_crash' })).status, 400);
  assert.equal((await post(crash, nativeHeaders)).status, 400);
  assert.equal((await post([{ ...crash, body: { is_top_level: 'false' } }], nativeHeaders)).status, 204);
  assert.equal((await post([crash], { ...nativeHeaders, Origin: 'https://example.com' })).status, 403);
  assert.equal((await post([crash], { ...nativeHeaders, 'Sec-Fetch-Site': 'cross-site' })).status, 403);
  assert.equal((await post('大'.repeat(2731), nativeHeaders)).status, 413);
  assert.equal((await post(Array(9).fill(crash), nativeHeaders)).status, 413);
  assert.equal((await post([crash], nativeHeaders, false)).status, 429);
  let remaining = 1;
  assert.equal((await post([crash, crash], nativeHeaders, () => remaining-- > 0)).status, 204);
  assert.equal(log.mock.callCount(), 1);
  assert.equal(remaining, -1);
});

test('the Worker enforces exact per-event schemas on enriched reports', async t => {
  const log = t.mock.method(console, 'log', () => {});
  const details = fault('at ' + origin + '/play/godot.js:1:2\nat wasm://wasm/ab:wasm-function[0]:0x1');
  const error = { ...sample, kind: 'js_error', gap: 0, ...context, ...details };
  const stall = { ...sample, ...context, relatedStackId: details.stackId };
  for (const valid of [error, stall, { ...stall, kind: 'resumed' }, { ...sample, ...context }]) {
    assert.equal((await post(valid)).status, 204);
    assert.deepEqual(log.mock.calls.at(-1).arguments, [{
      ...valid, message: 'prismfront.client ' + valid.kind, browser: 'chromium', platform: 'android',
    }]);
  }
  for (const invalid of [
    { ...sample, mode: 'menu' }, { ...sample, ...details }, { ...error, mode: 'private' },
    { ...error, phase: 'private' }, { ...error, exception: 'private' }, { ...error, script: site.filename },
    { ...error, script: 'unknown' }, { ...error, line: -1 }, { ...error, column: 1.5 },
    { ...error, wasmFunction: null }, { ...error, wasmOffset: 0x100000000 }, { ...error, wasmOffset: '0x1' },
    { ...error, stackId: ['0123456789abcdef'] }, { ...error, stackId: 'private' }, { ...error, message: 'private' },
    { ...error, stack: 'private', wasmOffset: undefined }, { ...error, kind: 'game_stall' },
    { ...error, ['__proto__']: {} }, { ...stall, kind: 'js_error' }, { ...stall, relatedStackId: 'private' },
  ]) assert.equal((await post(invalid)).status, 400);
  assert.equal(log.mock.callCount(), 4);
});
