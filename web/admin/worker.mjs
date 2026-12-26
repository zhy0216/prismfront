import { deleteSuggestion, listSuggestions, RequestError, saveSuggestion, setSuggestionStatus } from './suggestions.mjs';

const cookie = '__Secure-prismfront-admin';
const lifetime = 12 * 60 * 60;
const encoder = new TextEncoder();
const headers = {
  'Cache-Control': 'private, no-store',
  'Content-Security-Policy': "default-src 'self'; style-src 'self' 'unsafe-inline'; object-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'",
  'X-Content-Type-Options': 'nosniff',
  'Cross-Origin-Resource-Policy': 'same-origin',
  'Referrer-Policy': 'no-referrer',
  'X-Robots-Tag': 'noindex, nofollow',
};

function json(data, status = 200, extra = {}) {
  return Response.json(data, { status, headers: { ...headers, ...extra } });
}

function sessionCookie(token) {
  return { 'Set-Cookie': cookie + '=' + token + '; Path=/admin; Secure; HttpOnly; SameSite=Strict; Max-Age=' +
    (token ? lifetime : 0) };
}

const hex = bytes => Array.from(bytes, byte => byte.toString(16).padStart(2, '0')).join('');
const digest = async text => new Uint8Array(await crypto.subtle.digest('SHA-256', encoder.encode(text)));
// Rotating the Worker secret also invalidates all outstanding sessions.
const sessionDigest = async (env, token) => hex(await digest(env.ADMIN_PASSWORD + '\0' + token));

async function login(request, env) {
  const limit = await env.ADMIN_LOGIN_LIMITER.limit({ key: request.headers.get('CF-Connecting-IP') || 'local' });
  if (!limit.success) return json({ error: '登录尝试过多，请稍后再试。' }, 429, { 'Retry-After': '60' });
  const { password } = await readJson(request, 1024);
  if (typeof password !== 'string' ||
      !crypto.subtle.timingSafeEqual(await digest(password), await digest(env.ADMIN_PASSWORD)))
    return json({ error: '管理员密码不正确。' }, 401);

  const token = hex(crypto.getRandomValues(new Uint8Array(32)));
  const now = Date.now();
  await env.DB.batch([
    env.DB.prepare('DELETE FROM sessions WHERE expires <= ?').bind(now),
    env.DB.prepare('INSERT INTO sessions (digest, expires) VALUES (?, ?)')
      .bind(await sessionDigest(env, token), now + lifetime * 1000),
  ]);
  return json({ ok: true }, 200, sessionCookie(token));
}

async function session(request, env) {
  const cookies = request.headers.get('Cookie') || '';
  const token = cookies.split(';').map(item => item.trim())
    .find(item => item.startsWith(cookie + '='))?.slice(cookie.length + 1);
  if (!token || !/^[a-f0-9]{64}$/.test(token)) return null;
  const hash = await sessionDigest(env, token);
  const found = await env.DB.prepare('SELECT 1 FROM sessions WHERE digest = ? AND expires > ?')
    .bind(hash, Date.now()).first();
  return found ? hash : null;
}

async function readJson(request, limit = 65536) {
  let length = 0, raw = '';
  const decoder = new TextDecoder();
  for await (const part of request.body || []) {
    length += part.byteLength;
    if (length > limit) throw new RequestError(413, '提交的内容过长。');
    raw += decoder.decode(part, { stream: true });
  }
  let body;
  try { body = JSON.parse(raw + decoder.decode()); } catch { /* handled below */ }
  if (!body || typeof body !== 'object' || Array.isArray(body)) throw new RequestError(400, '请提交 JSON 对象。');
  return body;
}

async function asset(env, url, file) {
  const response = await env.ASSETS.fetch(new URL('/' + file, url));
  if (!response.ok) throw new RequestError(404, '找不到该资源。');
  return response;
}

async function handle(request, env, url) {
  const path = url.pathname;
  const read = request.method === 'GET' || request.method === 'HEAD';
  const page = path === '/admin' || path === '/admin/';
  // Only public login resources and versioned artwork are available before login.
  // Never forward arbitrary asset paths, especially catalog.json or editor.html.
  if (read && /^\/admin\/(?:login\.(?:js|css)|assets\/(?:prism\.svg|wordmark\.svg|queen\.webp|fonts\/(?:Serif-Bold\.otf|OFL\.txt)|(?:heroes|cards)\/[\w-]+\.webp))$/.test(path)) {
    const response = await asset(env, url, path.slice('/admin/'.length));
    return new Response(response.body, {
      headers: { ...headers, 'Content-Type': response.headers.get('Content-Type'), 'Cache-Control':
        path.startsWith('/admin/assets/') ? 'private, max-age=86400' : 'no-cache' },
    });
  }
  if (!env.DB || typeof env.ADMIN_PASSWORD !== 'string' || env.ADMIN_PASSWORD.length < 16 || !env.ADMIN_LOGIN_LIMITER)
    return json({ error: '后台暂未配置完成。' }, 503);
  if (!read) {
    if (request.headers.get('Origin') !== url.origin) return json({ error: '请在后台页面提交。' }, 403);
    if (request.headers.get('Content-Type')?.split(';')[0].trim() !== 'application/json')
      return json({ error: '仅支持 JSON 数据。' }, 415);
  }
  if (path === '/admin/api/login' && request.method === 'POST') return login(request, env);
  const hash = await session(request, env);
  if (page && read) {
    const response = await asset(env, url, hash ? 'editor.html' : 'login.html');
    return new Response(response.body, { headers: { ...headers, 'Content-Type': 'text/html; charset=utf-8' } });
  }
  if (path === '/admin/api/logout' && request.method === 'POST') {
    if (hash) await env.DB.prepare('DELETE FROM sessions WHERE digest = ?').bind(hash).run();
    return json({ ok: true }, 200, sessionCookie(''));
  }
  if (!hash) return json({ error: '请先登录后台。' }, 401);
  if (read && /^\/admin\/(?:editor\.(?:css|js)|skill-editor\.js|skills\.mjs|admin\.(?:js|css)|changes\.mjs|export\.mjs)$/.test(path)) {
    const file = path.slice('/admin/'.length);
    const response = await asset(env, url, file);
    return new Response(response.body, { headers: { ...headers, 'Content-Type':
      file.endsWith('.css') ? 'text/css; charset=utf-8' : 'text/javascript; charset=utf-8' } });
  }
  const catalog = async () => (await asset(env, url, 'catalog.json')).json();
  if (read && path === '/admin/api/cards') {
    const [cards, suggestions] = await Promise.all([catalog(), listSuggestions(env.DB)]);
    return json({ ...cards, suggestions });
  }
  if (read && path === '/admin/api/suggestions') return json({ suggestions: await listSuggestions(env.DB) });
  const match = path.match(/^\/admin\/api\/suggestions\/(PF1_\w+)$/);
  if (match && request.method === 'PUT')
    return json(await saveSuggestion(env.DB, await catalog(), match[1], await readJson(request)));
  if (match && request.method === 'PATCH')
    return json(await setSuggestionStatus(env.DB, match[1], await readJson(request)));
  if (match && request.method === 'DELETE') {
    await deleteSuggestion(env.DB, match[1], (await readJson(request)).version);
    return json({ ok: true });
  }
  return json({ error: '找不到该资源。' }, 404);
}

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    // The route must match /admin?… as well as /admin/*. Send unrelated
    // prefixes (e.g. /administrator) through to the existing site.
    if (url.pathname !== '/admin' && !url.pathname.startsWith('/admin/'))
      return url.hostname === 'playprismfront.com' ? fetch(request) : new Response(null, { status: 404 });
    if (url.protocol !== 'https:' && url.hostname === 'playprismfront.com') {
      url.protocol = 'https:';
      return Response.redirect(url, 308);
    }
    try {
      const response = await handle(request, env, url);
      return request.method === 'HEAD' ? new Response(null, response) : response;
    } catch (error) {
      if (error instanceof RequestError) return json({ error: error.message }, error.status);
      return json({ error: '后台暂时无法访问，请稍后重试。' }, 503);
    }
  },
};
