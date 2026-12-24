import { strict as assert } from 'node:assert';
import { readFileSync } from 'node:fs';
import test from 'node:test';
import vm from 'node:vm';
import worker from '../web/worker.mjs';

const origin = 'https://playprismfront.com';
const build = 'abc123456789';
const sample = { build, kind: 'main_stall', reason: 'other', uptime: 42, gap: 10 };
const script = readFileSync(new URL('../web/wwwroot/diagnostics.js', import.meta.url), 'utf8');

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
    events, send, pulse: frame => send({ type: 'pulse', frame }),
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
    return { success };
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
