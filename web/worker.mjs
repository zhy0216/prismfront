import { gameContext, isBuild, isStackId, validContext, validFault } from './wwwroot/diagnostic-details.mjs';

const gamePages = new Set(['/play', '/play/', '/play/index.html']);
const clientEvents = new Set([
  'main_stall', 'game_stall', 'resumed', 'webgl_lost', 'webgl_restored',
  'boot_error', 'engine_error', 'engine_exit', 'js_error', 'rejection',
]);
const clientReasons = new Set([
  'oom', 'bounds', 'unreachable', 'stack', 'null_reference', 'dotnet', 'abort', 'wasm', 'type', 'other',
]);
const seconds = n => Number.isInteger(n) && n >= 0 && n <= 86400;

async function gamePage(request, env) {
  const asset = await env.ASSETS.fetch(request);
  if (asset.status !== 304 && (asset.status !== 200 || !asset.headers.get('Content-Type')?.startsWith('text/html')))
    return asset;
  const response = new Response(asset.body, asset);
  // A dedicated group avoids subscribing to unrelated browser reports.
  response.headers.set('Reporting-Endpoints', 'crash-reporting="/play/diagnostics"');
  return response;
}

function crashEvent(report, origin) {
  if (report?.type !== 'crash' || typeof report.url !== 'string') return;
  const { body, age } = report;
  if (!body || typeof body !== 'object' || Array.isArray(body)) return;
  if ('is_top_level' in body && body.is_top_level !== true) return;
  let page;
  try { page = new URL(report.url); } catch { return; }
  if (page.origin !== origin || !gamePages.has(page.pathname)) return;

  // Never copy the browser's URL, stack, user agent or arbitrary crash keys into the log.
  const { build, mode, phase, uptime } = body.crash_report_api ?? {};
  const event = {
    kind: 'tab_crash', build: isBuild(build) ? build : 'unknown', ...gameContext(mode, phase),
    reason: ['oom', 'unresponsive'].includes(body.reason) ? body.reason : 'unknown',
    visibility: ['visible', 'hidden'].includes(body.visibility_state) ? body.visibility_state : 'unknown',
  };
  if (typeof uptime === 'string' && /^\d{1,5}$/.test(uptime) && seconds(+uptime)) event.uptime = +uptime;
  if (Number.isInteger(age) && age >= 0 && age <= 86400000) event.reportAge = Math.floor(age / 1000);
  return event;
}

function validFields(kind, fields) {
  const count = Object.keys(fields).length;
  if (!count) return true; // Tabs opened before the upgrade still send five fields.
  if (!validContext(fields)) return false;
  if (count === 2) return true;
  if (kind === 'main_stall' || kind === 'game_stall' || kind === 'resumed')
    return count === 3 && isStackId(fields.relatedStackId);
  return count === 9 && ['js_error', 'rejection', 'boot_error', 'engine_error'].includes(kind) &&
    validFault(fields);
}

async function recordDiagnostic(request, env, url) {
  if (request.method !== 'POST') return new Response(null, { status: 405, headers: { Allow: 'POST' } });
  const site = request.headers.get('Sec-Fetch-Site');
  if (request.headers.get('Origin') !== url.origin || (site && site !== 'same-origin'))
    return new Response(null, { status: 403 });
  const type = request.headers.get('Content-Type');
  const native = type === 'application/reports+json';
  if (!native && type !== 'application/json')
    return new Response(null, { status: 415 });
  const key = request.headers.get('CF-Connecting-IP') || 'local';
  if (!(await env.DIAGNOSTIC_LIMITER.limit({ key })).success)
    return new Response(null, { status: 429, headers: { 'Retry-After': '60' } });

  // Bound the stream even when a client omits Content-Length.
  const bytes = new Uint8Array(native ? 8192 : 512);
  let size = 0, data;
  try {
    for await (const chunk of request.body || []) {
      if (size + chunk.length > bytes.length) return new Response(null, { status: 413 });
      bytes.set(chunk, size);
      size += chunk.length;
    }
    data = JSON.parse(new TextDecoder().decode(bytes.subarray(0, size)));
  } catch { return new Response(null, { status: 400 }); }
  if (native) {
    if (!Array.isArray(data)) return new Response(null, { status: 400 });
    if (data.length > 8) return new Response(null, { status: 413 });
    let logged = false;
    for (const report of data) {
      const event = crashEvent(report, url.origin);
      if (!event) continue;
      // A browser may batch reports. Charge each additional log to the same IP limit.
      if (logged && !(await env.DIAGNOSTIC_LIMITER.limit({ key })).success) break;
      logDiagnostic(request, event);
      logged = true;
    }
    return new Response(null, { status: 204 });
  }
  const { build, kind, reason, uptime, gap, ...fields } = data ?? {};
  if (!clientEvents.has(kind) || !clientReasons.has(reason) || !seconds(uptime) || !seconds(gap) ||
      !isBuild(build) || !validFields(kind, fields))
    return new Response(null, { status: 400 });
  logDiagnostic(request, { kind, reason, build, uptime, gap, ...fields });
  return new Response(null, { status: 204 });
}

function logDiagnostic(request, event) {
  // Only fixed categories and bounded values enter Workers Logs, never raw headers or error text.
  const ua = request.headers.get('User-Agent') || '';
  const browser = /Edg(?:A|iOS)?\//.test(ua) ? 'edge' : /Firefox|FxiOS/.test(ua) ? 'firefox'
    : /Chrome|CriOS/.test(ua) ? 'chromium' : /Safari/.test(ua) ? 'safari' : 'other';
  const platform = /iPhone|iPad|iPod/.test(ua) ? 'ios' : /Android/.test(ua) ? 'android'
    : /Windows/.test(ua) ? 'windows' : /Macintosh/.test(ua) ? 'mac' : /Linux/.test(ua) ? 'linux' : 'other';
  console.log({ message: 'prismfront.client ' + event.kind, browser, platform, ...event });
}

// The ranked server owns code generation, throttling and verification. Only it
// can invoke this fixed template. Never echo or log the code, address or token.
async function sendCode(request, env) {
  if (request.method !== 'POST') return new Response(null, { status: 405, headers: { Allow: 'POST' } });
  const secret = env.PRISMFRONT_MAIL_SECRET;
  if (!/^[a-f0-9]{64}$/i.test(secret) || !env.EMAIL?.send) return new Response(null, { status: 503 });
  const encoder = new TextEncoder();
  const supplied = encoder.encode(request.headers.get('Authorization') || '');
  const expected = encoder.encode('Bearer ' + secret);
  if (supplied.length !== expected.length || !crypto.subtle.timingSafeEqual(supplied, expected)) {
    return new Response(null, { status: 401 });
  }

  const size = Number(request.headers.get('Content-Length'));
  if (!size || size > 2048) return new Response(null, { status: 400 });
  const { to, code } = (await request.json().catch(() => null)) ?? {};
  if (typeof code !== 'string' || !/^[0-9]{6}$/.test(code) ||
      typeof to !== 'string' || to.length > 254 ||
      !/^[a-z0-9.!#$%&'*+\/=?^_`{|}~-]{1,64}@[a-z0-9-]+(?:\.[a-z0-9-]+)+$/i.test(to)) {
    return new Response(null, { status: 400 });
  }
  try {
    const result = await env.EMAIL.send({
      from: 'noreply@mail.playprismfront.com',
      to,
      subject: 'Prismfront 账号验证码',
      text: `你的 Prismfront 验证码是 ${code}，5 分钟内有效。\n\n仅用于注册、绑定邮箱或登录。请勿将验证码告诉他人。若非本人操作，请忽略此邮件。`,
    });
    return new Response(null, { status: result?.messageId ? 204 : 502 });
  } catch {
    return new Response(null, { status: 502 });
  }
}

export default {
  fetch(request, env) {
    const url = new URL(request.url);
    // Both saved games and ranked credentials are scoped to the browser origin.
    if (url.hostname === 'www.playprismfront.com' ||
        (url.hostname === 'playprismfront.com' && url.protocol === 'http:')) {
      url.host = 'playprismfront.com';
      url.protocol = 'https:';
      return Response.redirect(url, 308);
    }

    if (url.pathname === '/play/diagnostics') return recordDiagnostic(request, env, url);
    if (url.pathname === '/internal/otp') return sendCode(request, env);
    if (url.pathname === '/pvp' || url.pathname === '/health') {
      if (request.method !== 'GET') return new Response(null, { status: 405, headers: { Allow: 'GET' } });
      if (url.pathname === '/pvp' && request.headers.get('Upgrade')?.toLowerCase() !== 'websocket') {
        return new Response('WebSocket required', { status: 426 });
      }
      // Leave WebSocket frames to the runtime. Only the two exact endpoints are public.
      const upstream = new Request(env.RANKED_ORIGIN + url.pathname, request);
      upstream.headers.delete('Cookie');
      upstream.headers.delete('Authorization');
      upstream.headers.delete('X-Prismfront-Proxy');
      upstream.headers.delete('X-Prismfront-IP');
      if (url.pathname === '/pvp' && env.PRISMFRONT_PROXY_SECRET) {
        upstream.headers.set('X-Prismfront-Proxy', env.PRISMFRONT_PROXY_SECRET);
        upstream.headers.set('X-Prismfront-IP', request.headers.get('CF-Connecting-IP') || '');
      }
      return fetch(upstream, { redirect: 'manual' });
    }
    if (gamePages.has(url.pathname) && (request.method === 'GET' || request.method === 'HEAD'))
      return gamePage(request, env);
    return env.ASSETS.fetch(request);
  },
};
