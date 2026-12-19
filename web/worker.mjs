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
    return env.ASSETS.fetch(request);
  },
};
