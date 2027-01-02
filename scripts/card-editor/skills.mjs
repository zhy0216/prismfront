// One editor section per independent rule. A play/choice and its target belong
// together, while each in-play rule can be removed independently.
export const timing = {
  round_began: '回合开始（部署前）', hero_deployed: '英雄部署后', pre_round: '回合前',
  combat_began: '战前', struck: '攻击命中后', struck_or_damaged: '攻击命中或非战斗伤害扣血后',
  combat_ended: '战斗后', round_ended: '回合结束',
  unit_moved: '单位移动后', stunned: '单位晕眩后', spell_resolved: '法术结算后',
  self_died: '自身阵亡时', minion_replacing: '己方普通小兵被顶替前',
};
export const ruleNames = { triggers: '触发技能', auras: '灵气', intercepts: '伤害拦截' };
export const flags = {
  stunned: '晕眩', divine_shield: '圣盾', taunt: '嘲讽', feeble: '虚弱', silenced: '沉默',
  quickstrike: '快攻', hero_crit: '攻击英雄伤害翻倍', fleeting: '战斗结束时消散',
};
export const stats = { atk: '攻击', health: '生命', armor: '护甲' };
export const sides = { red: '红', green: '绿', blue: '蓝' };
export const actions = {
  'act.hit': '造成伤害', 'act.heal': '治疗', 'act.draw': '抽牌', 'act.buff': '附魔',
  'act.summon': '召唤小兵', 'act.restore_crystals': '回复魔力', 'act.refresh_skill': '加速或刷新',
  'act.set_flag': '改变状态', 'act.silence': '沉默', 'act.destroy': '杀戮', 'act.bounce': '弹开',
  'act.shift': '移动', 'act.move_to': '移至指定位置', 'act.set_tag': '调整攻击方向',
  'act.drive': '长驱冲锋', 'act.mark_slot': '悬星标记',
  'act.charge': '积蓄雷能', 'act.chain_hit': '传导伤害', 'act.rapid_deploy': '快速部署', 'act.copy_hero': '复制英雄自身',
  'act.recruit': '收编敌方小兵', 'act.transform': '变为衍生小兵',
  'act.devour': '吞噬', 'act.sacrifice': '牺牲',
  'act.remove_copy': '移除本体或分身', 'act.transfer_damage': '接过伤势',
  'act.swap': '换位', 'act.strike': '发动攻击', 'act.strike_units': '按当前方向攻击敌军', 'act.duel': '战斗',
  'act.when': '条件判断', 'act.support': '援色', 'act.select_target': '选择第二目标',
};

// Keep game terms together when the browser's Chinese word breaker would split them.
const words = new Intl.Segmenter('zh-CN', { granularity: 'word' });
const cardTerms = /(让过并战斗|连续空格|普通小兵|快速施法|快速部署|快攻|收编|吞噬|牺牲|蓄雷|雷能|树卫|残影|战斗目标|生命上限|出牌效果|出牌时|召唤后|未受反抗|毗邻敌人|全体敌军|友方英雄|当前方向|发动攻击|战斗后|回合前|战前|本轮|近邻|[左右]?斜攻|直攻|右推|左拉|[左右]移|跃迁|[红绿蓝]援|透甲|晕眩|顺势|反伤|溢伤|护甲|圣盾|嘲讽|幼狼|灵芽|\+?\d+\/\+?\d+)/u;

export function* cardWords(text) {
  for (const [i, part] of text.split(cardTerms).entries()) {
    if (i % 2) yield part;
    else for (const { segment } of words.segment(part)) yield segment;
  }
}

export function skillList({ data, script }) {
  const list = [];
  if (data.kind === 'hero') {
    if (script.passive) list.push({ key: 'passive', title: '被动技能', rule: script.passive });
    if (script.active) list.push({ key: 'active', title: '主动技能', rule: script.active });
    return list;
  }
  if (script.play || script.chooseOne)
    list.push({ key: 'play', title: data.kind === 'spell' ? '法术效果' : '出牌效果', rule: script });
  for (const [key, title] of Object.entries(ruleNames)) {
    if (!Array.isArray(script[key])) continue;
    script[key].forEach((rule, index) => list.push({ key, title, rule, index }));
  }
  return list;
}

export function availableSkills({ data, script }) {
  const choices = {};
  if (data.kind === 'hero') {
    if (!script.passive) Object.assign(choices, { triggers: '被动技能 · 触发', auras: '被动技能 · 灵气' });
    if (!script.active) Object.assign(choices, { play: '主动技能 · 直接施放', chooseOne: '主动技能 · 选择分支' });
  } else if (data.collectible) {
    if (!script.play && !script.chooseOne) {
      choices.play = data.kind === 'spell' ? '法术效果' : '出牌效果';
      choices.chooseOne = '选择分支';
    }
    if (data.kind === 'minion') Object.assign(choices, ruleNames);
  }
  return choices;
}

export const zone = (side, area = 'board') => ({ op: 'sel.zone', side, zone: area });
const self = () => ({ op: 'sel.self' });
const selected = () => ({ op: 'sel.target' });
const controller = () => ({ op: 'sel.controller' });
const opposite = of => ({ op: 'sel.opposite', of });
const adjacent = of => ({ op: 'sel.adjacent', of });
const draw = () => ({ op: 'act.draw', player: controller(), count: 1 });
const hit = target => ({ op: 'act.hit', target, amount: 1 });

export function addSkill(card, key) {
  if (!Object.hasOwn(availableSkills(card), key)) throw Error('这张卡不能再添加该类型的技能。');
  const { script, data } = card;
  const hero = data.kind === 'hero';
  if (key === 'play' || key === 'chooseOne') {
    const skill = hero ? (script.active = { name: '新主动', text: '抽1张牌。', cost: 1, cooldown: 1 }) : script;
    if (key === 'chooseOne') {
      skill.chooseOne = [
        { id: 'draw', text: { zh: '抽1张牌' }, play: [draw()] },
        { id: 'hit', text: { zh: '全体敌军各受1伤' }, play: [hit(zone('enemy'))] },
      ];
      if (hero) skill.text = '抽1张牌或对全体敌军造成1伤。';
    } else skill.play = [draw()];
    return skill;
  }
  let rule;
  if (key === 'triggers') rule = { on: 'combat_began', zone: 'board', do: [hit(opposite(self()))] };
  if (key === 'auras') rule = { zone: 'board', affects: adjacent(self()), mods: { atk: 1 } };
  if (key === 'intercepts') rule = {
    intercept: 'act.hit', filter: { target: self() },
    cond: { op: 'cond.has_flag', of: self(), flag: 'divine_shield' },
    effect: { kind: 'cancel' }, then: [{ op: 'act.set_flag', target: self(), flag: 'divine_shield', value: false }],
  };
  if (hero) {
    const text = key === 'auras' ? '灵气。近邻攻击+1。' : '战前，对正面敌军造成1伤。';
    script.passive = { name: '新被动', text, [key]: [rule] };
    return script.passive;
  }
  (script[key] ??= []).push(rule);
  return rule;
}

export function removeSkill(script, { key, index }) {
  if (key === 'play') {
    delete script.target;
    delete script.play;
    delete script.chooseOne;
  } else if (index == null) delete script[key];
  else {
    script[key].splice(index, 1);
    if (!script[key].length) delete script[key];
  }
}

export const buffOnly = on => on === 'unit_moved' || on === 'stunned';
export const hitTiming = on => on === 'struck' || on === 'struck_or_damaged';

export function sacrificeTarget(op) {
  if (op === 'act.devour') return { op: 'sel.minus', of: zone('friendly'), exclude: self() };
  if (op === 'act.sacrifice') return zone('friendly');
}

export function damageModes({ counter, target, sacrificed }) {
  const modes = { fixed: '固定伤害' };
  if (counter) modes['num.trigger_count'] = counter === 'match' ? '初始值加此前触发次数' : '等于本轮触发次数';
  if (target) modes['num.target_armor'] = '等于第一目标的剩余护甲';
  if (sacrificed) modes['num.sacrificed_attack'] = '等于牺牲前的攻击力';
  return modes;
}

export function allowedActions({ on, intercept, play, support, spell, target, chosen, hero, first, copyHero, singleSpell, singleSkill }) {
  if (intercept) return ['act.set_flag'];
  if (on === 'self_died') return ['act.rapid_deploy'];
  if (on === 'minion_replacing') return ['act.bounce'];
  if (on === 'struck_or_damaged') return ['act.hit'];
  if (hero && on === 'unit_moved' && first) return ['act.buff', 'act.summon'];
  if (buffOnly(on)) return ['act.buff'];
  return Object.keys(actions).filter(op => {
    if (op === 'act.support') return support;
    if (op === 'act.rapid_deploy') return false;
    if (op === 'act.copy_hero' || op === 'act.drive') return copyHero && first;
    if (op === 'act.mark_slot') return singleSkill && first && target && !chosen;
    if (op === 'act.strike_units') return singleSpell && first;
    if (op === 'act.charge') return hero && on === 'spell_resolved';
    if (op === 'act.chain_hit') return hero && play && target && first && !chosen;
    if (op === 'act.recruit') return hero && play && target && chosen;
    if (op === 'act.transform') return hero && play && target;
    if (op === 'act.remove_copy' || op === 'act.sacrifice') return spell && play && target && first && !chosen;
    if (op === 'act.transfer_damage' || op === 'act.devour') return !spell && !hero && play && target && first && !chosen;
    if (op === 'act.swap') return chosen || (!spell && target);
    if (op === 'act.strike' || op === 'act.duel') return play && (!spell || target);
    // This binding is handled separately, before any effects.
    return op !== 'act.select_target';
  });
}

export function newAction(op, { target, chosen, spell, color, on, sacrificed }, bundle) {
  const friend = target ? selected() : spell ? zone('friendly') : self();
  const enemy = target ? selected() : spell ? zone('enemy') : opposite(self());
  switch (op) {
    case 'act.drive': return { op, to: { op: 'slot.chosen' }, max: 3, amount: 2 };
    case 'act.mark_slot': return { op, target: selected(), amount: 4 };
    case 'act.bounce': return { op, target: on === 'minion_replacing' ? { op: 'sel.event', field: 'target' } : enemy };
    case 'act.draw': return draw();
    case 'act.restore_crystals': return { op, player: controller(), amount: 1 };
    case 'act.transform': case 'act.summon': {
      const token = Object.values(bundle.cards).find(c => c.data.kind === 'minion' && !c.data.collectible);
      if (op === 'act.transform') return { op, target: selected(), card: token.id };
      return { op, player: controller(), card: token.id, count: 1, ...(on === 'unit_moved' && { placement: 'vacated' }) };
    }
    case 'act.charge': return { op, max: 3 };
    case 'act.chain_hit': return { op, target: selected(), amount: 2 };
    case 'act.rapid_deploy': return { op, ench: 'PF1_KINDLE_ENCH' };
    case 'act.copy_hero': return { op, to: { op: 'slot.chosen' } };
    case 'act.recruit': return { op, target: selected(), from: { op: 'sel.chosen' } };
    case 'act.remove_copy': case 'act.devour': case 'act.sacrifice': return { op, target: selected() };
    case 'act.transfer_damage': return { op, target: selected(), amount: 3 };
    case 'act.buff': return { op, target: friend, ench: Object.keys(bundle.enchantments)[0] };
    case 'act.heal': case 'act.refresh_skill': return { op, target: friend, amount: 1 };
    case 'act.set_flag': return { op, target: enemy, flag: 'stunned', value: true };
    case 'act.set_tag': return { op, target: friend, tag: 'direction', value: 1 };
    case 'act.shift': return { op, target: friend, delta: 1 };
    case 'act.move_to': return { op, target: friend, to: { op: 'slot.first_empty', side: 'friendly' } };
    case 'act.swap': return { op, a: friend, b: chosen ? { op: 'sel.chosen' } : self() };
    case 'act.strike_units': return { op, target: { op: 'sel.filter', of: zone('friendly'), kind: 'hero' } };
    case 'act.strike': case 'act.duel':
      return { op, attacker: friend, target: chosen ? { op: 'sel.chosen' } : opposite(structuredClone(friend)) };
    case 'act.support': return { op, color: Object.keys(sides).find(c => c !== color), do: [draw()] };
    case 'act.when': return { op, cond: { op: 'cond.exists', of: enemy }, then: [draw()] };
    case 'act.hit':
      if (on === 'struck_or_damaged') return hit(zone('enemy', 'base'));
      return sacrificed ? { op, target: zone('enemy', 'base'), amount: { op: 'num.sacrificed_attack' } } : hit(enemy);
    default: return { op, target: enemy };
  }
}

export function groupPlay(rule) {
  return !!rule.target && JSON.stringify(rule.play?.[0]?.target) === JSON.stringify(rule.target);
}

export function changeTriggerMode(rule, mode) {
  const match = mode === 'match' || mode === 'matchCooldown';
  if (mode !== 'limit' && !match && usesSelector(rule, 'num.trigger_count'))
    return '请先将随触发次数增加的伤害改为固定伤害。';
  if (match) rule.counter = 'match';
  else {
    delete rule.counter;
    delete rule.counterStart;
  }
  if (mode === 'limit') rule.limit ??= 1;
  else delete rule.limit;
  if (mode === 'cooldown' || mode === 'matchCooldown') rule.cooldown ??= 1;
  else delete rule.cooldown;
}

export function usesSelector(value, op, field) {
  if (!value || typeof value !== 'object') return false;
  return value.op === op && (!field || field === value.field) ||
    Object.values(value).some(child => usesSelector(child, op, field));
}

export function selectorChoices({ target, chosen, on, spell, player, hero, strikeUnits }, tokens) {
  if (strikeUnits) return [zone('friendly'), ...['hero', 'minion'].map(kind =>
    ({ op: 'sel.filter', of: zone('friendly'), kind }))];
  if (player) return [controller(), zone('enemy', 'base')];
  const choices = [];
  if (target) choices.push(selected(), adjacent(selected()), opposite(selected()));
  if (chosen) choices.push({ op: 'sel.chosen' });
  if (hitTiming(on)) choices.push({ op: 'sel.event', field: 'source' },
    { op: 'sel.event', field: 'target' }, adjacent({ op: 'sel.event', field: 'target' }));
  if (buffOnly(on) || ['spell_resolved', 'minion_replacing', 'combat_began'].includes(on))
    choices.push({ op: 'sel.event', field: 'target' });
  if (!spell) choices.push(self(), adjacent(self()), opposite(self()));
  if (hero && on) choices.push({ op: 'sel.combat_target' });
  if (hero) {
    choices.push({ op: 'sel.filter', of: { op: 'sel.minus', of: zone('friendly'), exclude: self() }, blocked: true });
    choices.push({ op: 'sel.filter', of: zone('enemy'), blocked: false },
      { op: 'sel.filter', of: zone('enemy'), kind: 'hero', blocked: false },
      { op: 'sel.filter', of: zone('friendly'), kind: 'minion', blocked: false },
      { op: 'sel.filter', of: zone('friendly'), kind: 'minion', blocked: false, withoutFlag: 'stunned' });
  }
  for (const side of ['enemy', 'friendly']) {
    choices.push(zone(side));
    for (const kind of ['hero', 'minion']) choices.push({ op: 'sel.filter', of: zone(side), kind });
    choices.push({ op: 'sel.filter', of: zone(side), damaged: true }, zone(side, 'base'));
  }
  choices.push(zone('both'), zone('enemy', ['board', 'base']));
  choices.push({ op: 'sel.filter', of: zone('friendly'), kind: 'hero', damaged: true });
  if (spell) {
    const envoys = { op: 'sel.filter', of: zone('friendly'), card: 'PF1_HERO_MIRROR' };
    choices.push(envoys, { ...envoys, copy: true }, opposite(envoys), { ...opposite(envoys), fallbackBase: true });
  }
  if (!spell) {
    for (const kind of ['hero', 'minion']) choices.push({ op: 'sel.filter', of: adjacent(self()), kind });
    choices.push({ op: 'sel.minus', of: zone('friendly'), exclude: self() });
  }
  for (const card of Object.keys(tokens)) choices.push({ op: 'sel.filter', of: zone('friendly'), card });
  return choices;
}

export function selectorName(sel, tokens = {}) {
  const of = () => selectorName(sel.of, tokens);
  switch (sel?.op) {
    case 'sel.self': return '自身';
    case 'sel.target': return '所选目标';
    case 'sel.chosen': return '第二目标';
    case 'sel.controller': return '己方玩家';
    case 'sel.combat_target': return '自身的战斗目标';
    case 'sel.event': return sel.field === 'source' ? '事件来源' : '事件目标';
    case 'sel.adjacent': return of() + '的近邻';
    case 'sel.opposite': return of() + '正面' + (sel.fallbackBase ? '（空位各打基地）' : '');
    case 'sel.minus': return of() + '（除' + selectorName(sel.exclude, tokens) + '）';
    case 'sel.zone': {
      const side = { friendly: '友方', enemy: '敌方', both: '双方' }[sel.side];
      return side + (sel.zone === 'base' ? '基地' : Array.isArray(sel.zone) ? '单位和基地' : '单位');
    }
    case 'sel.filter': {
      let label = of();
      if (sel.card === 'PF1_HERO_MIRROR') label = label.replace(/单位$/, '') +
        (sel.copy ? '镜海使者分身' : sel.copy === false ? '镜海使者本体' : '镜海使者与分身');
      else if (sel.kind || sel.card) label = label.replace(/单位$/, '') +
        (sel.card ? tokens[sel.card] ?? sel.card : sel.kind === 'hero' ? '英雄' : '小兵');
      if ('damaged' in sel) label += sel.damaged ? '（受伤）' : '（未受伤）';
      if ('diagonal' in sel) label += sel.diagonal ? '（斜攻）' : '（直攻）';
      if ('blocked' in sel) label += sel.blocked ? '（正面有敌军）' : '（未受反抗）';
      if (sel.maxCost != null) label += '（≤' + sel.maxCost + '费）';
      if (sel.hasFlag) label += '（' + flags[sel.hasFlag] + '）';
      if (sel.withoutFlag) label += '（无' + flags[sel.withoutFlag] + '）';
      return label;
    }
    default: return '自定义目标';
  }
}

export function changeTargetMode(rule, mode) {
  // PF1 infers a group from equality with the first action's selector.
  // Keep nested references bound when switching from a single target to a group.
  const first = rule.play[0];
  if (mode !== 'single' && (first.op === 'act.mark_slot' || rule.play.some(a => a.placement === 'target_slot')))
    return '请先更改依赖单个目标格的效果。';
  if ((mode === 'auto' || mode === 'group') && usesSelector(rule.play, 'num.target_armor'))
    return '按剩余护甲造成伤害需要选择第一目标。';
  if (mode !== 'group' && first.op === 'act.strike_units') return '按当前方向攻击敌军须作用于整组友军。';
  if (mode !== 'auto' && (usesSelector(rule.play, 'slot.chosen') || first.placement === 'chosen'))
    return '请先更改选空格的效果。';
  if (mode !== 'auto' && rule.play.some(a => a.includeEntering)) return '请先关闭后续入场加成。';
  if (mode !== 'single' && (sacrificeTarget(first.op) || ['act.remove_copy', 'act.transfer_damage'].includes(first.op)))
    return '该效果需要选择单个目标。';
  if (mode !== 'single' && first.op === 'act.chain_hit') return '传导伤害需要先选择一个目标。';
  if ((mode === 'auto' || mode === 'group') &&
      ['act.recruit', 'act.transform', 'slot.opposite'].some(op => usesSelector(rule.play, op)))
    return '请先更改依赖所选目标的效果。';
  const group = rule.target ?? (first.target?.op === 'sel.zone' ? first.target : zone('enemy'));
  const bindFirst = !rule.target || groupPlay(rule);
  if (first.op === 'act.select_target') {
    if (usesSelector(rule.play, 'sel.chosen')) return '请先将使用「第二目标」的效果改为其他目标。';
    rule.play.shift();
  }
  function replace(value) {
    if (!value || typeof value !== 'object') return value;
    if (value.op === 'sel.target') return structuredClone(group);
    for (const key of Object.keys(value)) value[key] = replace(value[key]);
    return value;
  }
  if (mode === 'single' || mode === 'double') {
    rule.target = group;
    if (bindFirst && first.target) first.target = selected();
    if (mode === 'double') rule.play.unshift({ op: 'act.select_target',
      from: { op: 'sel.minus', of: structuredClone(group), exclude: selected() } });
  } else {
    replace(rule.play);
    if (mode === 'group') {
      rule.target = group;
      first.target = structuredClone(group);
    } else delete rule.target;
  }
}
