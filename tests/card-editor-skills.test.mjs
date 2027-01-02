import assert from 'node:assert/strict';
import test from 'node:test';
import { loadCards } from '../scripts/card-editor/storage.mjs';
import {
  actions, addSkill, allowedActions, availableSkills, cardWords, changeTargetMode, changeTriggerMode, flags, groupPlay, newAction,
  damageModes, removeSkill, ruleNames, sacrificeTarget, selectorChoices, selectorName, skillList, timing, usesSelector, zone,
} from '../scripts/card-editor/skills.mjs';

const { bundle } = loadCards();
const copy = id => structuredClone(bundle.cards[id]);

test('催锋排除自身，震城保留命中筛选并只对基地造成伤害', () => {
  const { target } = copy('PF1_HERO_RED').script.active;
  assert.equal(selectorName(target), '友方单位（除自身）（正面有敌军）');
  assert.ok(selectorChoices({ hero: true }, {}).some(s => JSON.stringify(s) === JSON.stringify(target)));
  const [rule] = copy('PF1_HERO_BULL').script.passive.triggers;
  assert.equal(timing[rule.on], '攻击命中或非战斗伤害扣血后');
  assert.deepEqual(allowedActions(rule), ['act.hit']);
  assert.deepEqual(newAction('act.hit', rule, bundle).target, zone('enemy', 'base'));
  assert.ok(selectorChoices(rule, {}).some(s => s.op === 'sel.event' && s.field === 'target'));
});

test('盾击伤害依赖第一目标的剩余护甲，不能改为整组或自动施放', () => {
  const { script } = copy('PF1_R50');
  assert.equal(script.play.at(-1).amount.op, 'num.target_armor');
  for (const mode of ['group', 'auto']) {
    assert.match(changeTargetMode(script, mode), /剩余护甲/);
    assert.deepEqual(script, bundle.cards.PF1_R50.script);
  }
});

test('吞噬和牺牲限定卡牌类型、第一步和单个友军目标', () => {
  for (const [id, op, label, range] of [
    ['PF1_R44', 'act.devour', '吞噬', '友方单位（除自身）'],
    ['PF1_R47', 'act.sacrifice', '牺牲', '友方单位'],
  ]) {
    const { data, script } = copy(id);
    const context = { spell: data.kind === 'spell', play: true, target: true, first: true };
    assert.equal(actions[op], label);
    assert.ok([...cardWords(data.text.zh)].includes(label));
    assert.ok(allowedActions(context).includes(op));
    for (const invalid of [{ spell: !context.spell }, { spell: false, hero: true }, { play: false },
      { first: false }, { target: false }, { chosen: true }])
      assert.ok(!allowedActions({ ...context, ...invalid }).includes(op));
    assert.deepEqual(newAction(op, context, bundle), script.play[0]);
    assert.deepEqual(sacrificeTarget(op), script.target);
    assert.equal(selectorName(script.target), range);
    for (const mode of ['auto', 'double', 'group']) assert.match(changeTargetMode(script, mode), /单个目标/);
    assert.deepEqual(script, bundle.cards[id].script);
  }
});

test('牺牲后新增伤害默认按牺牲前攻击力伤敌方基地，其他伤害不提供此公式', () => {
  const formula = 'num.sacrificed_attack';
  const spell = { spell: true, play: true, target: true };
  const after = { ...spell, sacrificed: true };
  assert.equal(damageModes(after)[formula], '等于牺牲前的攻击力');
  assert.deepEqual(newAction('act.hit', after, bundle), bundle.cards.PF1_R47.script.play[1]);
  for (const context of [spell, { ...spell, spell: false }, { counter: 'match' }]) {
    assert.equal(damageModes(context)[formula], undefined);
    assert.equal(newAction('act.hit', context, bundle).amount, 1);
  }
});

test('蓄雷可在整场累计、累计并冷却和每轮计数间切换，保留伤害公式', () => {
  const { script } = copy('PF1_HERO_TEMPEST');
  assert.equal(script.active, undefined);
  const [trigger] = script.passive.triggers;
  const rule = structuredClone(trigger);
  assert.equal(rule.counter, 'match');
  assert.equal(rule.counterStart, 1);
  assert.equal(rule.cooldown, 1);
  assert.equal(rule.limit, undefined);
  assert.ok(changeTriggerMode(rule, 'cooldown'));
  assert.deepEqual(rule, trigger);
  assert.equal(changeTriggerMode(rule, 'match'), undefined);
  assert.equal(rule.cooldown, undefined);
  assert.equal(rule.counterStart, 1);
  assert.equal(changeTriggerMode(rule, 'matchCooldown'), undefined);
  assert.deepEqual(rule, trigger);
  assert.equal(changeTriggerMode(rule, 'limit'), undefined);
  assert.equal(rule.counter, undefined);
  assert.equal(rule.counterStart, undefined);
  assert.equal(rule.cooldown, undefined);
  assert.equal(rule.limit, 1);
  assert.ok(changeTriggerMode(rule, ''));
  assert.equal(changeTriggerMode(rule, 'matchCooldown'), undefined);
  assert.deepEqual(rule.do, trigger.do);
});

test('英雄的空格、对位、传导与收编不能切换成会丢失绑定的施放方式', () => {
  for (const [code, modes] of Object.entries({
    BLUE: ['single', 'double', 'group'], MIRROR: ['single', 'double', 'group'], LIONESS: ['auto', 'group'],
    GREEN: ['auto', 'group', 'single'], STAG: ['auto', 'group'],
  })) {
    const card = copy('PF1_HERO_' + code);
    for (const mode of modes) {
      assert.ok(changeTargetMode(card.script.active, mode), code + ' ' + mode);
      assert.deepEqual(card, bundle.cards[card.id]);
    }
  }
  const chain = { target: zone('enemy'), play: [newAction('act.chain_hit', { target: true }, bundle)] };
  for (const mode of ['auto', 'double', 'group']) assert.ok(changeTargetMode(chain, mode));
});

test('分身、选格、转伤与后续入场加成保留各自的目标范围', () => {
  for (const [code, modes] of Object.entries({
    G18: ['single', 'group', 'double'], G33: ['single', 'group', 'double'],
    B15: ['auto', 'group', 'double'], R37: ['auto', 'group', 'double'],
  })) {
    const card = copy('PF1_' + code);
    for (const mode of modes) {
      assert.ok(changeTargetMode(card.script, mode), code + ' ' + mode);
      assert.deepEqual(card, bundle.cards[card.id]);
    }
  }
  const spell = { first: true, target: true, spell: true, play: true };
  const fighter = { ...spell, spell: false };
  const skill = { ...fighter, hero: true, chosen: true };
  for (const [context, action] of [
    [spell, copy('PF1_B15').script.play[0]], [fighter, copy('PF1_R37').script.play[0]],
    [skill, copy('PF1_HERO_GREEN').script.active.play[1]],
  ]) {
    assert.ok(allowedActions(context).includes(action.op));
    assert.ok(!allowedActions({ ...context, target: false }).includes(action.op));
    assert.deepEqual(newAction(action.op, context, bundle), action);
  }
  const tide = copy('PF1_B33').script;
  assert.ok(groupPlay(tide));
  assert.equal(selectorName(tide.target), '友方镜海使者与分身正面（空位各打基地）');
  assert.equal(selectorName(copy('PF1_B15').script.target), '友方镜海使者与分身');
  for (const [code, context] of [['B33', spell], ['B15', spell], ['R37', fighter]]) {
    const target = copy('PF1_' + code).script.target;
    assert.ok(selectorChoices(context, {}).some(s => JSON.stringify(s) === JSON.stringify(target)));
  }
});

test('积蓄雷能、复燃、原位留影和传导只在对应的技能位置可用', () => {
  const hero = { hero: true, first: true };
  const spell = { ...hero, on: 'spell_resolved' };
  const active = { ...hero, play: true, target: true };
  assert.ok(allowedActions(spell).includes('act.charge'));
  assert.ok(!allowedActions({ ...spell, hero: false }).includes('act.charge'));
  assert.ok(allowedActions(active).includes('act.chain_hit'));
  assert.ok(!allowedActions({ ...active, first: false }).includes('act.chain_hit'));
  assert.ok(!allowedActions({ ...active, chosen: true }).includes('act.chain_hit'));
  const mirror = { ...hero, play: true, copyHero: true };
  assert.ok(allowedActions(mirror).includes('act.copy_hero'));
  assert.ok(!allowedActions(active).includes('act.copy_hero'));
  assert.ok(!allowedActions({ ...mirror, first: false }).includes('act.copy_hero'));
  assert.deepEqual(newAction('act.copy_hero', mirror, bundle), bundle.cards.PF1_HERO_MIRROR.script.active.play[0]);
  const death = { ...hero, on: 'self_died' };
  assert.deepEqual(allowedActions(death), ['act.rapid_deploy']);
  const grant = newAction('act.rapid_deploy', death, bundle);
  assert.equal(bundle.enchantments[grant.ench].attachesTo, 'hero');
  const move = { ...hero, on: 'unit_moved' };
  assert.deepEqual(allowedActions(move), ['act.buff', 'act.summon']);
  assert.equal(newAction('act.summon', move, bundle).placement, 'vacated');
  assert.equal(flags.quickstrike, '快攻');
  assert.equal(selectorName({ op: 'sel.combat_target' }), '自身的战斗目标');
});

test('卡面预览换行时保持关键词和数值完整', () => {
  const text = '快速施法。绿援出牌时未受反抗的近邻+1/+1。';
  const parts = [...cardWords(text)];
  assert.equal(parts.join(''), text);
  for (const term of ['快速施法', '绿援', '出牌时', '未受反抗', '近邻', '+1/+1'])
    assert.ok(parts.includes(term), term);
});

test('回合前与战前可分别选用，卡面预览保留完整的回合前关键词', () => {
  assert.equal(timing.pre_round, '回合前');
  assert.equal(timing.combat_began, '战前');
  for (const id of ['PF1_G14', 'PF1_G39', 'PF1_G13', 'PF1_B12', 'PF1_HERO_ECLIPSE']) {
    const { data, script } = copy(id);
    assert.equal(timing[(script.passive ?? script).triggers[0].on], '回合前', id);
    assert.ok([...cardWords(script.passive?.text ?? data.text.zh)].includes('回合前'), id);
  }
  assert.ok([...cardWords(copy('PF1_B23').data.text.zh)].includes('召唤后'));
});

test('编辑器区分战斗、发动攻击和战斗后，目标与状态沿用牌面用词', () => {
  assert.equal(actions['act.duel'], '战斗');
  assert.equal(actions['act.strike'], '发动攻击');
  assert.equal(timing.combat_ended, '战斗后');
  assert.equal(actions['act.bounce'], '弹开');
  assert.equal(actions['act.destroy'], '杀戮');
  assert.equal(ruleNames.auras, '灵气');
  assert.equal(skillList(copy('PF1_R03'))[0].title, '出牌效果');
  assert.equal(flags.stunned, '晕眩');
  assert.equal(flags.feeble, '虚弱');
  assert.equal(flags.divine_shield, '圣盾');
  assert.equal(selectorName({ op: 'sel.adjacent', of: { op: 'sel.target' } }), '所选目标的近邻');
  const of = zone('friendly');
  assert.equal(selectorName({ op: 'sel.filter', of, kind: 'minion', blocked: false }), '友方小兵（未受反抗）');
});

test('读取全卡表不改写脚本，逐个删除技能后不留空数组或悬空目标', () => {
  for (const original of Object.values(bundle.cards)) {
    const card = structuredClone(original);
    const skills = skillList(card);
    assert.deepEqual(card, original);
    for (const entry of skills.reverse()) removeSkill(card.script, entry);
    assert.deepEqual(card.script, {}, card.id);
  }
});

test('可重复添加触发和灵气，删除其中一个不会改变其他技能或模板', () => {
  const card = copy('PF1_G19');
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

test('按英雄、法术和衍生小兵限定技能类型，主动、被动可分别替换', () => {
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

test('万军破城只在法术的单步效果中可选，出手范围限于整组友军', () => {
  const op = 'act.strike_units';
  const context = { spell: true, play: true, first: true, singleSpell: true };
  assert.equal(actions[op], '按当前方向攻击敌军');
  assert.ok(allowedActions(context).includes(op));
  assert.ok(!allowedActions({ ...context, first: false }).includes(op));
  assert.ok(!allowedActions({ ...context, singleSpell: false }).includes(op));
  assert.ok(!allowedActions({ on: 'struck' }).includes(op));
  const choices = selectorChoices({ strikeUnits: true }, {});
  assert.deepEqual(choices.map(s => selectorName(s)), ['友方单位', '友方英雄', '友方小兵']);
  const action = newAction(op, context, bundle);
  assert.deepEqual(action.target, choices[1]);
  const script = { target: structuredClone(action.target), play: [action] };
  assert.ok(groupPlay(script));
  for (const mode of ['auto', 'single', 'double']) assert.ok(changeTargetMode(script, mode));
  assert.deepEqual(script, bundle.cards.PF1_R32.script);
  const words = [...cardWords('全体友方英雄按当前方向攻击敌军一次。')];
  assert.ok(words.includes('友方英雄') && words.includes('当前方向'));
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

test('灰路烽火的技能保留选格、标记、让过和换防的约束', () => {
  const drive = copy('PF1_HERO_CHARIOT').script.active;
  const star = copy('PF1_HERO_ORACLE').script.active;
  const [ferry] = copy('PF1_HERO_FERRY').script.passive.triggers;
  const [drum] = copy('PF1_HERO_DRUMMER').script.passive.triggers;
  const single = { hero: true, play: true, first: true, singleSkill: true };
  for (const [skill, context] of [[drive, { ...single, copyHero: true }], [star, { ...single, target: true }]]) {
    const [action] = skill.play;
    assert.ok(allowedActions(context).includes(action.op));
    assert.ok(!allowedActions({ ...context, first: false }).includes(action.op));
    assert.deepEqual(newAction(action.op, context, bundle), action);
    assert.ok(changeTargetMode(skill, 'double'));
  }
  assert.deepEqual(allowedActions(ferry), ['act.bounce']);
  assert.deepEqual(newAction('act.bounce', ferry, bundle), ferry.do[0]);
  assert.ok(selectorChoices({ ...drum, player: true }, {}).some(s => s.op === drum.filter.target.op));
  assert.ok(changeTargetMode(copy('PF1_G78').script, 'auto'));
});
