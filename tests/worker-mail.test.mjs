import { strict as assert } from 'node:assert';
import { timingSafeEqual } from 'node:crypto';
import test from 'node:test';
import worker from '../web/worker.mjs';

// Cloudflare exposes this comparison on SubtleCrypto.
crypto.subtle.timingSafeEqual ??= timingSafeEqual;
const secret = 'ab'.repeat(32);
const sample = { to: 'player+pf@example.com', code: '001234' };

function post(body, send, auth = secret, configured = secret) {
  const json = JSON.stringify(body);
  return worker.fetch(new Request('https://playprismfront.com/internal/otp', {
    method: 'POST',
    headers: { Authorization: 'Bearer ' + auth, 'Content-Length': String(Buffer.byteLength(json)) },
    body: json,
  }), { EMAIL: { send }, PRISMFRONT_MAIL_SECRET: configured });
}

test('only authenticated OTP requests can send to one mailbox', async () => {
  let calls = 0;
  const send = async () => { calls++; return { messageId: 'id' }; };
  assert.equal((await post(sample, send, '', '')).status, 503);
  assert.equal((await post(sample, send, '')).status, 401);
  assert.equal((await post(sample, send, 'aa'.repeat(32))).status, 401);
  for (const invalid of [
    { code: 123456 }, { code: '12345' }, { code: '123456\n' },
    { to: [sample.to] }, { to: 'p@example.org,other@example.com' },
    { to: 'p@example.org\r\nBcc: other@example.com' }, { extra: 'x'.repeat(2048) },
  ]) assert.equal((await post({ ...sample, ...invalid }, send)).status, 400);
  assert.equal(calls, 0);
});

test('template is fixed and successful deliveries require a message ID', async () => {
  let sent;
  const response = await post({ ...sample, subject: 'override', cc: 'extra@example.com' }, async message => {
    sent = message;
    return { messageId: 'id' };
  });
  assert.equal(response.status, 204);
  assert.equal(sent.from, 'noreply@mail.playprismfront.com');
  assert.equal(sent.to, sample.to);
  assert.equal(sent.subject, 'Prismfront 账号验证码');
  assert.equal(sent.cc, undefined);
  assert.match(sent.text, /001234，5 分钟/);
  assert.equal((await post(sample, async () => ({}))).status, 502);
  const error = await post(sample, async () => { throw new Error(sample.to); });
  assert.equal(error.status, 502);
  assert.equal(await error.text(), '');
});
