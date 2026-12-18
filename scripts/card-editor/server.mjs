import { spawn } from 'node:child_process';
import { createReadStream, readFileSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { loadCards, saveCard } from './storage.mjs';

const root = resolve(import.meta.dirname, '../..');
const files = new Map([
  ['/', ['index.html', 'text/html; charset=utf-8']],
  ['/editor.js', ['editor.js', 'text/javascript; charset=utf-8']],
  ['/skill-editor.js', ['skill-editor.js', 'text/javascript; charset=utf-8']],
  ['/skills.mjs', ['skills.mjs', 'text/javascript; charset=utf-8']],
  ['/editor.css', ['editor.css', 'text/css; charset=utf-8']],
  ['/assets/prism.svg', ['../../assets/prism.svg', 'image/svg+xml']],
  ['/assets/fonts/Serif-Bold.otf', ['../../assets/fonts/Serif-Bold.otf', 'font/otf']],
]);

// data.art is a logical name. Use the game's atlas order and column counts.
const art = {};
const source = readFileSync(join(root, 'ui/CardLibrary.cs'), 'utf8');
for (const [, atlas, cells] of source.matchAll(/\["([a-z0-9_-]+)"\]\s*=\s*\[([^\]]+)\]/g)) {
  const path = '/assets/cards/' + atlas + '.png';
  files.set(path, ['../..' + path, 'image/png']);
  const ids = JSON.parse('[' + cells + ']');
  const columns = ids.length > 4 ? 4 : 2;
  ids.forEach((cell, index) => {
    if (cell == null) return;
    const id = 'PF1_' + cell;
    art[id] = { atlas, columns, index };
    if (cell.startsWith('HERO_')) {
      const illustration = '/assets/heroes/' + id + '.webp';
      art[id].illustration = illustration;
      files.set(illustration, ['../..' + illustration, 'image/webp']);
    }
  });
}

function sendFile(req, res, [name, mime]) {
  const file = join(import.meta.dirname, name);
  const { size, mtimeMs } = statSync(file);
  const etag = '"' + size + '-' + mtimeMs + '"';
  res.setHeader('Cache-Control', 'no-cache');
  res.setHeader('ETag', etag);
  if (req.headers['if-none-match'] === etag) return res.writeHead(304).end();
  res.writeHead(200, { 'Content-Type': mime, 'Content-Length': size });
  createReadStream(file).on('error', () => res.destroy()).pipe(res);
}

export function createEditorServer(options = {}) {
  return createServer(async (req, res) => {
    res.setHeader('Content-Security-Policy', "default-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'");
    res.setHeader('X-Content-Type-Options', 'nosniff');
    res.setHeader('Cross-Origin-Resource-Policy', 'same-origin');
    res.setHeader('Cache-Control', 'no-store');
    function json(status, body) {
      res.writeHead(status, { 'Content-Type': 'application/json; charset=utf-8' });
      res.end(JSON.stringify(body));
    }
    try {
      const host = req.socket.localPort === 80 ? '127.0.0.1' : '127.0.0.1:' + req.socket.localPort;
      if (req.headers.host !== host) return json(403, { error: '仅支持本机地址。' });
      const path = req.url.split('?')[0];
      if (req.method === 'GET') {
        if (files.has(path)) return sendFile(req, res, files.get(path));
        if (path === '/api/cards') {
          const snapshot = loadCards(options);
          const missing = Object.keys(snapshot.bundle.cards).find(id => !art[id]);
          if (missing) throw Error('请检查 ui/CardLibrary.cs 的卡图映射，缺少 ' + missing);
          return json(200, { ...snapshot, art });
        }
      }
      const match = path.match(/^\/api\/cards\/(PF1_\w+)$/);
      if (req.method !== 'PUT' || !match) return json(404, { error: '找不到资源。' });
      if (req.headers.origin !== 'http://' + host) return json(403, { error: '请从本机编辑器保存。' });
      if (req.headers['content-type']?.split(';')[0] !== 'application/json')
        return json(415, { error: '仅支持 JSON 数据。' });
      let raw = '';
      req.setEncoding('utf8');
      for await (const part of req) {
        raw += part;
        if (raw.length > 65536) return json(413, { error: '单张卡牌内容过长。' });
      }
      let input;
      try { input = JSON.parse(raw); }
      catch { return json(400, { error: '提交的 JSON 格式有误。' }); }
      json(200, await saveCard(match[1], input, options));
    } catch (error) {
      if (!error.statusCode) console.error(error);
      json(error.statusCode || 500, { error: error.message });
    }
  });
}

if (fileURLToPath(import.meta.url) === process.argv[1]) {
  const port = Number(process.argv[2] || 4178);
  const url = 'http://127.0.0.1:' + port;
  const server = createEditorServer();
  server.on('error', err => {
    console.error(err.code === 'EADDRINUSE' ? '端口已占用，请用 --port 指定其他端口。' : err.message);
    process.exitCode = 1;
  });
  server.listen(port, '127.0.0.1', () => {
    console.log('棱镜前线 · 卡牌编辑器  ' + url + '  （按 Ctrl+C 停止）');
    if (process.argv[3] !== '1') return;
    const opener = { darwin: 'open', win32: 'explorer.exe' }[process.platform] || 'xdg-open';
    const browser = spawn(opener, [url], { stdio: 'ignore', detached: true });
    browser.on('error', () => console.warn('请在浏览器中打开 ' + url));
    browser.unref();
  });
}
