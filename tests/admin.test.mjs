import assert from 'node:assert/strict';
import { timingSafeEqual } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';
import test from 'node:test';
import { loadCards } from '../scripts/card-editor/storage.mjs';
import { changes } from '../web/admin/changes.mjs';
import { exportFile } from '../web/admin/export.mjs';
import { listSuggestions, saveSuggestion } from '../web/admin/suggestions.mjs';
import worker from '../web/admin/worker.mjs';

crypto.subtle.timingSafeEqual ??= timingSafeEqual;
const origin = 'https://playprismfront.com';
const source = loadCards();
const migration = readFileSync(new URL('../web/admin/migrations/0001_suggestions.sql', import.meta.url), 'utf8');
const statusMigration = readFileSync(new URL('../web/admin/migrations/0002_suggestion_status.sql', import.meta.url), 'utf8');

// Use real SQLite statements and constraints. Only adapt D1's result shape.
function fixture(t) {
  const db = new DatabaseSync(':memory:');
  db.exec(migration);
  db.exec(statusMigration);
  t.after(() => db.close());
  const env = {
    DB: {
      prepare(sql) {
        const stmt = db.prepare(sql);
        let args = [];
        return {
          bind(...values) { args = values; return this; },
          run: () => ({ meta: stmt.run(...args) }),
          first: () => stmt.get(...args) ?? null,
          all: () => ({ results: stmt.all(...args) }),
        };
      },
      batch: statements => statements.map(stmt => stmt.run()),
    },
    ADMIN_PASSWORD: 'temporary-admin-test-password',
    ADMIN_LOGIN_LIMITER: { limit: () => ({ success: true }) },
    ASSETS: {
      fetch(url) {
        const file = new URL(url).pathname;
        if (file === '/catalog.json') return Response.json(source);
        return new Response(file);
      },
    },
  };
  const send = (path = '', method = 'GET', body, cookie = '', headers) => worker.fetch(new Request(origin + '/admin' + path, {
    method, headers: { Origin: origin, 'Content-Type': 'application/json', Cookie: cookie, ...headers },
    body: typeof body === 'string' ? body : JSON.stringify(body),
  }), env);
  const login = async () => {
    const res = await send('/api/login', 'POST', { password: env.ADMIN_PASSWORD });
    assert.equal(res.status, 200);
    const cookie = res.headers.get('Set-Cookie');
    assert.match(cookie, /; Path=\/admin; Secure; HttpOnly; SameSite=Strict; Max-Age=43200/);
    return cookie.split(';')[0];
  };
  return { db, env, send, login };
}

function suggestion(id = 'PF1_G07') {
  return { revision: source.revision, card: structuredClone(source.bundle.cards[id]),
    description: source.descriptions[id], note: '', version: null };
}

test('后台只公开登录页，页面、资源和接口均在服务端检查会话，退出和换密即失效', async t => {
  const { db, env, send, login } = fixture(t);
  for (const path of ['', '/', '?from=bookmark']) {
    const response = await send(path);
    assert.equal(await response.text(), '/login.html');
    assert.match(response.headers.get('Cache-Control'), /no-store/);
    assert.match(response.headers.get('Content-Security-Policy'), /frame-ancestors 'none'/);
  }
  for (const path of ['/api/cards', '/api/suggestions', '/editor.html', '/editor.js', '/catalog.json'])
    assert.equal((await send(path)).status, 401);
  for (const method of ['PUT', 'PATCH', 'DELETE'])
    assert.equal((await send('/api/suggestions/PF1_G07', method, {})).status, 401);
  assert.equal((await send('/api/login', 'POST', { password: 'wrong' })).status, 401);
  assert.equal((await send('/api/login', 'POST', { password: env.ADMIN_PASSWORD }, '', { Origin: 'https://example.org' })).status, 403);
  assert.equal((await send('/api/login', 'POST', 'a'.repeat(1025))).status, 413);
  assert.equal((await send('/api/login', 'POST', 'bad json')).status, 400);
  const token = await login();
  assert.equal((await (await send('', 'GET', undefined, token)).text()), '/editor.html');
  assert.equal((await send('/catalog.json', 'GET', undefined, token)).status, 404);
  assert.equal((await send('/api/cards', 'GET', undefined, token)).status, 200);
  assert.equal((await send('/api/logout', 'POST', {}, token, { Origin: '' })).status, 403);
  const logout = await send('/api/logout', 'POST', {}, token);
  assert.match(logout.headers.get('Set-Cookie'), /Max-Age=0/);
  assert.equal((await send('/api/cards', 'GET', undefined, token)).status, 401);
  const expired = await login();
  db.exec('UPDATE sessions SET expires = 0');
  assert.equal((await send('/api/cards', 'GET', undefined, expired)).status, 401);
  const old = await login();
  env.ADMIN_PASSWORD += '-rotated';
  assert.equal((await send('/api/cards', 'GET', undefined, old)).status, 401);
  env.ADMIN_LOGIN_LIMITER.limit = () => ({ success: false });
  assert.equal((await send('/api/login', 'POST', { password: env.ADMIN_PASSWORD })).status, 429);
  delete env.ADMIN_PASSWORD;
  assert.equal((await send('/api/login', 'POST', {})).status, 503);
});

test('升级后旧记录待处理，完结或重开只变更状态和版本，检查并发与再次编辑', async t => {
  const old = new DatabaseSync(':memory:');
  old.exec(migration);
  old.exec("INSERT INTO suggestions VALUES ('PF1_G07', 'v1', 'old', '{}', '{}', '保留说明', 'date')");
  old.exec(statusMigration);
  assert.equal(old.prepare('SELECT status FROM suggestions').get().status, 'pending');
  assert.throws(() => old.exec("UPDATE suggestions SET status='other'"), /CHECK/);
  old.close();

  const { send, login } = fixture(t);
  const first = await login(), second = await login();
  const path = '/api/suggestions/PF1_G07';
  const note = { ...suggestion(), note: '调整费用' };
  note.card.data.cost++;
  const item = await (await send(path, 'PUT', note, first)).json();
  assert.equal(item.status, 'pending');
  const patch = { status: 'done', version: item.version };
  assert.equal((await send(path, 'PATCH', patch, second, { Origin: '' })).status, 403);
  assert.equal((await send(path, 'PATCH', { ...patch, status: 'other' }, second)).status, 422);
  assert.equal((await send(path, 'PATCH', { ...patch, note: '覆盖' }, second)).status, 422);
  assert.equal((await send(path, 'PATCH', { status: 'done' }, second)).status, 409);
  const done = await (await send(path, 'PATCH', patch, second)).json();
  assert.notEqual(done.version, item.version);
  assert.deepEqual(done, { ...item, version: done.version, status: 'done' });
  assert.equal((await send(path, 'PATCH', patch, first)).status, 409);
  assert.equal((await send(path, 'DELETE', { version: item.version }, first)).status, 409);
  assert.equal((await send(path, 'PUT', { ...note, version: item.version }, first)).status, 409);
  const next = await (await send('/api/suggestions/PF1_R40', 'PUT',
    { ...suggestion('PF1_R40'), note: '另一条' }, first)).json();
  const list = async () => (await (await send('/api/suggestions', 'GET', undefined, first)).json()).suggestions;
  assert.deepEqual(await list(), [next, done]);
  const opened = await (await send(path, 'PATCH', { status: 'pending', version: done.version }, first)).json();
  assert.deepEqual(opened, { ...item, version: opened.version });
  const reviewed = await (await send(path, 'PATCH', { ...patch, version: opened.version }, second)).json();
  const edited = await (await send(path, 'PUT', { ...note, note: '新反馈', version: reviewed.version }, first)).json();
  assert.equal(edited.status, 'pending');
  assert.equal(edited.note, '新反馈');
  assert.equal((await send(path, 'PATCH', { ...patch, version: reviewed.version }, second)).status, 409);
  assert.ok((await list()).some(entry => entry.version === next.version && entry.status === 'pending'));
});

test('按卡保存和更新建议，两次登录共享，拒绝过期覆盖、误删和删除后重建的旧版本', async t => {
  const { send, login } = fixture(t);
  const one = await login(), two = await login();
  const url = '/api/suggestions/PF1_G07';
  const input = suggestion();
  input.card.data.cost++;
  input.description = '圣盾。';
  input.note = '  增加费用，简化卡面。  ';
  const first = await send(url, 'PUT', input, one);
  assert.equal(first.status, 200);
  const item = await first.json();
  assert.equal(item.note, input.note.trim());
  assert.deepEqual(item.original.card, source.bundle.cards.PF1_G07);
  assert.equal(item.original.description, source.descriptions.PF1_G07);
  assert.equal(item.proposed.card.data.text.zh, input.description);
  assert.equal(item.proposed.card.data.cost, item.original.card.data.cost + 1);
  assert.deepEqual(changes(item.original, item.proposed).map(f => f.label), ['费用', '卡面文案']);
  const cards = await (await send('/api/cards', 'GET', undefined, two)).json();
  assert.deepEqual(cards.bundle, source.bundle);
  assert.deepEqual(cards.descriptions, source.descriptions);
  assert.deepEqual(cards.suggestions, [item]);
  assert.equal((await send(url, 'PUT', input, two)).status, 409);
  input.version = item.version;
  input.note = '更新建议';
  const update = await (await send(url, 'PUT', input, two)).json();
  assert.notEqual(update.version, item.version);
  assert.deepEqual(update.original, item.original);
  assert.equal((await send(url, 'PUT', input, one)).status, 409);
  assert.equal((await send(url, 'DELETE', { version: item.version }, one)).status, 409);
  assert.equal((await send(url, 'DELETE', { version: update.version }, two)).status, 200);
  assert.equal((await send(url, 'PUT', { ...input, version: update.version }, two)).status, 409);
  const recreated = await (await send(url, 'PUT', { ...input, version: null }, two)).json();
  assert.equal((await send(url, 'DELETE', { version: update.version }, one)).status, 409);
  const list = await (await send('/api/suggestions', 'GET', undefined, one)).json();
  assert.deepEqual(list.suggestions, [recreated]);
  assert.deepEqual(loadCards(), source);
});

test('每张卡都能只写说明。后续卡表变动不改写原卡快照', async t => {
  const { env } = fixture(t);
  for (const card of Object.values(source.bundle.cards)) {
    const input = { ...suggestion(card.id), note: '只写说明' };
    const item = await saveSuggestion(env.DB, source, card.id, input);
    assert.deepEqual(item.proposed, item.original, card.id);
  }
  const list = await listSuggestions(env.DB);
  assert.equal(list.length, Object.keys(source.bundle.cards).length);
  const item = list.find(entry => entry.cardId === 'PF1_G07');
  const next = structuredClone(source);
  next.bundle.bundleId = 'new';
  next.bundle.cards.PF1_G07.data.cost++;
  next.revision = 'new';
  const input = { ...suggestion(), note: '更新旧建议', version: item.version };
  await assert.rejects(saveSuggestion(env.DB, next, 'PF1_G07', input), { status: 409 });
  const updated = await saveSuggestion(env.DB, next, 'PF1_G07', { ...input, revision: next.revision });
  assert.deepEqual(updated.original, item.original);
  assert.equal(updated.bundleId, item.bundleId);
});

test('拦截跨站写入、空建议、错误卡牌、非法数值、异常脚本和超长请求', async t => {
  const { send, login } = fixture(t);
  const cookie = await login();
  const put = (body, headers) => send('/api/suggestions/PF1_G07', 'PUT', body, cookie, headers);
  assert.equal((await put(suggestion(), { Origin: 'https://example.org' })).status, 403);
  assert.equal((await put(suggestion(), { 'Content-Type': 'text/plain' })).status, 415);
  assert.equal((await put('字'.repeat(22000))).status, 413);
  assert.equal((await put({ ...suggestion(), revision: 'stale' })).status, 409);
  assert.equal((await put(suggestion())).status, 422);
  for (const mutate of [
    data => { data.card.id = 'PF1_R01'; },
    data => { data.card.data.tags.health = 0; },
    data => { data.card.data.cost = 2.5; },
    data => { data.card.data.name.zh = ''; },
    data => { data.card.data.colors = ['red']; },
    data => { data.card.script = []; },
    data => { data.card.script.play = [null]; },
    data => { data.description = '字'.repeat(19); },
    data => { data.note = '字'.repeat(2001); },
  ]) {
    const body = { ...suggestion(), note: '修改' };
    mutate(body);
    assert.equal((await put(body)).status, 422, String(mutate));
  }
  assert.deepEqual((await (await send('/api/suggestions', 'GET', undefined, cookie)).json()).suggestions, []);
});

test('导出保留技能差异、原卡、建议和多行说明，转义表格公式、Markdown 和 CSV 特殊字符', async t => {
  const { env } = fixture(t);
  const body = suggestion('PF1_HERO_BLUE');
  body.card.script.active.cooldown++;
  body.note = '=1+1, "引号"\n<script> | 备注';
  const entry = await saveSuggestion(env.DB, source, body.card.id, body);
  const onlyText = await saveSuggestion(env.DB, source, 'PF1_G07', { ...suggestion(), note: '只改说明' });
  const list = [entry, { ...onlyText, status: 'done' }];
  const json = JSON.parse(exportFile(list, 'json').text);
  assert.equal(json.suggestions.length, 2);
  assert.deepEqual(json.suggestions.map(item => item.status), ['pending', 'done']);
  assert.deepEqual(json.suggestions[0].original, entry.original);
  assert.deepEqual(json.suggestions[0].proposed, entry.proposed);
  assert.equal(json.suggestions[0].changes[0].path, 'card.script.active.cooldown');
  assert.equal(json.suggestions[0].changes[0].label, '主动技能 · 冷却');
  assert.equal(json.suggestions[0].note, body.note);
  assert.deepEqual(json.suggestions[1].changes, []);
  const md = exportFile(list, 'md').text;
  assert.ok(md.includes('待处理') && md.includes('已完成'));
  assert.ok(md.includes('主动技能 · 冷却') && md.includes('只改说明'));
  assert.ok(md.includes('&lt;script&gt; \\| 备注') && !md.includes('<script>'));
  const csv = exportFile(list, 'csv').text;
  assert.ok(csv.includes('建议状态') && csv.includes('待处理') && csv.includes('已完成'));
  assert.ok(csv.startsWith('\uFEFF'));
  assert.ok(csv.includes(`"'=1+1, ""引号""\n<script> | 备注"`));
  assert.ok(csv.includes('仅说明') && csv.includes('只改说明'));
});
