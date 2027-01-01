import assert from 'node:assert/strict';
import { execFileSync } from 'node:child_process';
import { appendFileSync, copyFileSync, mkdtempSync, readdirSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import test from 'node:test';
import { loadCards, saveCard } from '../scripts/card-editor/storage.mjs';
import { addSkill, removeSkill, skillList } from '../scripts/card-editor/skills.mjs';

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
  // 去掉圣盾后，4 费白板需要比 3 费的林海巨兽更耐打。
  card.data.tags.health = 8;
  const description = '没有出牌效果。';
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

test('不能保存被另一张同色牌完全替代的改动', async t => {
  const options = copyData(t);
  const original = loadCards(options);
  const card = structuredClone(original.bundle.cards.PF1_R07);
  card.script.play.pop();
  await assert.rejects(saveCard(card.id, {
    revision: original.revision, card, description: '一名友方英雄本轮+2攻。',
  }, options), { statusCode: 422, message: /疾风号角.*PF1_R27.*烈火架势.*PF1_R07/ });
  assert.deepEqual(loadCards(options), original);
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

test('英雄可单独删除主动、清空技能，再添加新的主动和被动并保存', async t => {
  const options = copyData(t);
  let current = loadCards(options);
  const id = 'PF1_HERO_RED';
  const card = structuredClone(current.bundle.cards[id]);
  const passive = current.bundle.cards[id].script.passive;
  async function save() {
    const input = { card, description: current.descriptions[id], revision: current.revision };
    current = await saveCard(id, input, options);
    const saved = loadCards(options).bundle.cards[id];
    assert.deepEqual(saved.script, card.script);
    return saved.script;
  }
  removeSkill(card.script, skillList(card).find(s => s.key === 'active'));
  assert.deepEqual(await save(), { passive });
  removeSkill(card.script, skillList(card)[0]);
  assert.deepEqual(await save(), {});
  const active = addSkill(card, 'play');
  active.name = '春雨';
  active.play[0].count = 2;
  active.text = '抽2张牌。';
  assert.deepEqual(await save(), { active });
  const aura = addSkill(card, 'auras');
  assert.deepEqual(await save(), { active, passive: aura });
  active.cost = 0;
  await assert.rejects(save(), { statusCode: 422, message: /技能费用/ });
  assert.deepEqual(loadCards(options), current);
});

test('小兵同时添加出牌效果、触发、灵气和拦截后能通过游戏校验', async t => {
  const options = copyData(t);
  const { bundle, descriptions, revision } = loadCards(options);
  const card = bundle.cards.PF1_G01;
  card.script = {};
  for (const key of ['play', 'triggers', 'auras', 'intercepts']) addSkill(card, key);
  const saved = await saveCard(card.id, { revision, card, description: descriptions[card.id] }, options);
  assert.deepEqual(saved.bundle.cards[card.id].script, card.script);
});
