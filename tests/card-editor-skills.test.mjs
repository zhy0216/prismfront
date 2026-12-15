import assert from 'node:assert/strict';
import test from 'node:test';
import { loadCards } from '../scripts/card-editor/storage.mjs';
import {
  addSkill, allowedActions, availableSkills, changeTargetMode, groupPlay, newAction,
  removeSkill, skillList, usesSelector, zone,
} from '../scripts/card-editor/skills.mjs';

const { bundle } = loadCards();
const copy = id => structuredClone(bundle.cards[id]);

test('读取全卡表不改写脚本，逐个删除技能后不留空数组或悬空目标', () => {
  for (const original of Object.values(bundle.cards)) {
    const card = structuredClone(original);
    const skills = skillList(card);
    assert.deepEqual(card, original);
    for (const entry of skills.reverse()) removeSkill(card.script, entry);
    assert.deepEqual(card.script, {}, card.id);
  }
});

test('可重复添加触发和光环，删除其中一个不会改变其他技能或模板', () => {
  const card = copy('PF1_R05');
  const second = addSkill(card, 'triggers');
  addSkill(card, 'auras');
  addSkill(card, 'play');
  second.do[0].amount = 5;
  removeSkill(card.script, skillList(card).find(s => s.key === 'triggers'));
  assert.deepEqual(card.script.triggers, [second]);
  assert.equal(card.script.auras.length, 1);
  assert.equal(addSkill(card, 'triggers').do[0].amount, 1);
  assert.throws(() => addSkill(card, 'chooseOne'));
  removeSkill(card.script, skillList(card).find(s => s.key === 'play'));
  addSkill(card, 'chooseOne');
  assert.equal(card.script.chooseOne.length, 2);
  assert.equal(card.script.play, undefined);
});

test('按英雄、法术和衍生随从限定技能类型，主动、被动可分别替换', () => {
  const hero = copy('PF1_HERO_MOON');
  assert.deepEqual(availableSkills(hero), {});
  removeSkill(hero.script, skillList(hero).find(s => s.key === 'active'));
  assert.deepEqual(hero.script.passive, bundle.cards[hero.id].script.passive);
  assert.throws(() => addSkill(hero, 'triggers'));
  addSkill(hero, 'chooseOne');
  removeSkill(hero.script, skillList(hero).find(s => s.key === 'passive'));
  addSkill(hero, 'triggers');
  assert.ok(hero.script.active.chooseOne);
  assert.equal(hero.script.passive.triggers.length, 1);
  assert.equal(hero.script.passive.auras, undefined);
  const spell = copy('PF1_B09');
  assert.throws(() => addSkill(spell, 'auras'));
  assert.deepEqual(availableSkills(copy('PF1_WOLF')), {});
});

test('整组、单体与自动结算切换会同步首个动作和嵌套引用', () => {
  const { script } = copy('PF1_B09');
  assert.ok(groupPlay(script));
  changeTargetMode(script, 'single');
  assert.equal(script.play[0].target.op, 'sel.target');
  assert.ok(!groupPlay(script));
  changeTargetMode(script, 'group');
  assert.deepEqual(script, bundle.cards.PF1_B09.script);
  const conditional = copy('PF1_HERO_FROST').script.active;
  changeTargetMode(conditional, 'auto');
  assert.ok(!usesSelector(conditional, 'sel.target'));
  assert.equal(conditional.target, undefined);
  assert.deepEqual(conditional.play[0].cond.of, zone('enemy'));
});

test('第二目标先于效果绑定，仍被引用时不能移除', () => {
  const { script } = copy('PF1_B01');
  assert.match(changeTargetMode(script, 'single'), /第二目标/);
  assert.deepEqual(script, bundle.cards.PF1_B01.script);
  script.play.splice(1, 1);
  changeTargetMode(script, 'single');
  assert.equal(script.play[0].op, 'act.draw');
  changeTargetMode(script, 'double');
  assert.equal(script.play[0].op, 'act.select_target');
  assert.equal(script.play[0].from.exclude.op, 'sel.target');
});

test('技能效果按触发时机和援色限制可用动作', () => {
  assert.deepEqual(allowedActions({ on: 'unit_moved' }), ['act.buff']);
  assert.deepEqual(allowedActions({ on: 'stunned' }), ['act.buff']);
  assert.deepEqual(allowedActions({ intercept: true }), ['act.set_flag']);
  assert.ok(!allowedActions({ on: 'struck' }).includes('act.strike'));
  assert.ok(!allowedActions({ play: true }).includes('act.support'));
  const context = { play: true, support: true, target: true, chosen: true, color: 'red' };
  for (const op of allowedActions(context)) {
    const action = newAction(op, context, bundle);
    assert.equal(action.op, op);
    if (op === 'act.support') assert.notEqual(action.color, context.color);
    if (op === 'act.summon') assert.equal(bundle.cards[action.card].data.collectible, false);
    if (op === 'act.buff') assert.ok(bundle.enchantments[action.ench]);
  }
});
