import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { appendFileSync, copyFileSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { loadCards, saveCard } from '../scripts/card-editor/storage.mjs';

const prepare = 'source scripts/prepare-godot.sh >/dev/null; printf "%s" "$godot_bin"';
process.env.GODOT_BIN = execFileSync('bash', ['-ec', prepare], {
  cwd: new URL('..', import.meta.url), encoding: 'utf8',
});

const files = ['cards.json', 'descriptions.json', 'presets.json'];

function copyData(t) {
  const dataDir = mkdtempSync(join(tmpdir(), 'prismfront-storage-'));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  for (const file of files) copyFileSync(new URL('../data/' + file, import.meta.url), join(dataDir, file));
  return { dataDir };
}

test('保存单卡时同步文案，并按游戏规则重算操作列表和指纹', async t => {
  const options = copyData(t);
  const { bundle, descriptions, revision } = loadCards(options);
  // 圣枝护卫独用这组圣盾判定操作，跃迁学徒的移动操作已有多张牌共用。
  const card = bundle.cards.PF1_G07;
  card.data.cost++;
  card.data.name.zh = '新护卫🌱';
  card.script = {};
  const description = '没有入场效果。';
  const saved = await saveCard(card.id, { revision, card, description }, options);
  assert.notEqual(saved.bundle.bundleId, bundle.bundleId);
  assert.notEqual(saved.revision, revision);
  const removed = ['cond.and', 'cond.gt', 'num.field'];
  assert.ok(removed.every(op => bundle.opsUsed.includes(op)));
  assert.deepEqual(saved.bundle.opsUsed, bundle.opsUsed.filter(op => !removed.includes(op)));
  card.data.text.zh = description;
  assert.deepEqual(saved.bundle.cards, bundle.cards);
  assert.deepEqual(saved.descriptions, { ...descriptions, [card.id]: description });
  assert.deepEqual(loadCards(options), saved);
  await assert.rejects(saveCard(card.id, { revision, card, description }, options), { statusCode: 409 });
});

test('只改独立文案时保留原卡表及指纹', async t => {
  const options = copyData(t);
  const { bundle, revision } = loadCards(options);
  const card = bundle.cards.PF1_G01;
  const description = '嘲讽。';
  const saved = await saveCard(card.id, { revision, card, description }, options);
  assert.deepEqual(saved.bundle, bundle);
  assert.notEqual(saved.revision, revision);
  assert.equal(saved.descriptions[card.id], description);
});

test('非法字段、超长文案和无效效果均不落盘', async t => {
  const options = copyData(t);
  const original = loadCards(options);
  const { bundle, descriptions, revision } = loadCards(options);
  const card = bundle.cards.PF1_B01;
  const save = (description = descriptions[card.id]) => saveCard(card.id, { revision, card, description }, options);
  await assert.rejects(save('字'.repeat(19)), { statusCode: 422 });
  await assert.rejects(save('不允许\n换行'), { statusCode: 422 });
  card.data.text = '无效';
  await assert.rejects(save(), { statusCode: 422, message: /data\.text/ });
  delete card.data.text;
  card.script.play[0].op = 'act.invalid';
  await assert.rejects(save(), { statusCode: 422, message: /^\$\.cards\.PF1_B01\.script\.play\[0\].*未知动作[^\n]*$/ });
  assert.deepEqual(loadCards(options), original);
  assert.deepEqual(readdirSync(options.dataDir).sort(), files);
});

test('校验期间外部文件有改动时拒绝覆盖', async t => {
  const options = copyData(t);
  const { revision, bundle } = loadCards(options);
  const card = bundle.cards.PF1_G01;
  card.data.cost++;
  const pending = saveCard(card.id, { revision, card, description: '吸引敌军出击。' }, options);
  const path = join(options.dataDir, 'descriptions.json');
  appendFileSync(path, '\n');
  const external = readFileSync(path, 'utf8');
  await assert.rejects(pending, { statusCode: 409 });
  assert.equal(readFileSync(path, 'utf8'), external);
  assert.deepEqual(loadCards(options).bundle, loadCards().bundle);
});
