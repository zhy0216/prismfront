import assert from 'node:assert/strict';
import { once } from 'node:events';
import { copyFileSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { createEditorServer } from '../scripts/card-editor/server.mjs';

test('卡牌编辑器只提供编辑资源，并拒绝跨站写入', async t => {
  const dataDir = mkdtempSync(join(tmpdir(), 'prismfront-http-'));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  for (const file of ['cards.json', 'descriptions.json', 'presets.json'])
    copyFileSync(new URL('../data/' + file, import.meta.url), join(dataDir, file));

  const server = createEditorServer({ dataDir });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  t.after(() => server.close());
  const origin = 'http://127.0.0.1:' + server.address().port;
  const html = await fetch(origin + '/');
  assert.equal(html.status, 200);
  assert.match(html.headers.get('content-type'), /^text\/html/);
  assert.match(await html.text(), /<script\b/i);
  for (const path of ['/editor.js', '/skill-editor.js', '/skills.mjs']) {
    const module = await fetch(origin + path);
    assert.equal(module.status, 200, path);
    assert.match(module.headers.get('content-type'), /^text\/javascript/);
  }

  const api = origin + '/api/cards';
  const { bundle, descriptions, revision, art } = await (await fetch(api)).json();
  const source = readFileSync(join(dataDir, 'cards.json'), 'utf8');
  assert.deepEqual(bundle, JSON.parse(source));
  assert.ok(revision);
  const ids = Object.keys(bundle.cards).sort();
  assert.deepEqual(Object.keys(descriptions).sort(), ids);
  assert.deepEqual(Object.keys(art).sort(), ids);
  assert.equal(new Set(Object.values(art).map(({ atlas, index }) => atlas + '/' + index)).size, ids.length);
  assert.deepEqual(art.PF1_R07, { atlas: 'vanguard', columns: 2, index: 3 });
  assert.deepEqual(art.PF1_B35, { atlas: 'glacier', columns: 2, index: 1 });
  assert.deepEqual(art.PF1_HERO_TEMPEST, {
    atlas: 'rising', columns: 4, index: 13, illustration: '/assets/heroes/PF1_HERO_TEMPEST.webp',
  });
  const heroes = ids.filter(id => bundle.cards[id].data.kind === 'hero');
  assert.deepEqual(ids.filter(id => art[id].illustration), heroes);
  for (const id of heroes) {
    assert.equal(art[id].illustration, '/assets/heroes/' + id + '.webp');
    const image = await fetch(origin + art[id].illustration);
    assert.equal(image.status, 200, id);
    assert.equal(image.headers.get('content-type'), 'image/webp');
    assert.equal(Buffer.from(await image.arrayBuffer()).toString('ascii', 8, 12), 'WEBP');
  }
  const png = await fetch(origin + '/assets/cards/ember.png');
  assert.equal(png.status, 200);
  assert.equal(png.headers.get('content-type'), 'image/png');
  assert.ok((await png.arrayBuffer()).byteLength > 0);

  for (const path of ['/data/cards.json', '/scripts/card-editor/storage.mjs', '/assets/cards/..%2F..%2Fdata%2Fcards.json',
    '/assets/heroes/PF1_R07.webp', '/assets/heroes/PF1_HERO_RED.webp.import']) {
    const response = await fetch(origin + path);
    assert.ok([400, 403, 404].includes(response.status), path);
  }
  const card = bundle.cards.PF1_R07;
  card.data.cost++;
  const body = JSON.stringify({ revision, card, description: descriptions[card.id] });
  for (const headers of [
    { Origin: 'https://other.example', 'Content-Type': 'application/json' },
    { 'Content-Type': 'application/json' },
    { Origin: origin, 'Content-Type': 'text/plain' },
  ]) {
    const response = await fetch(api + '/' + card.id, { method: 'PUT', headers, body });
    assert.ok([400, 403, 415].includes(response.status), JSON.stringify(headers));
  }
  assert.equal(readFileSync(join(dataDir, 'cards.json'), 'utf8'), source);
});
