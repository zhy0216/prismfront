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
