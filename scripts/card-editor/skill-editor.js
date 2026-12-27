import {
  actions, addSkill, allowedActions, availableSkills, buffOnly, changeTargetMode, changeTriggerMode, damageModes, flags, groupPlay,
  hitTiming, newAction, removeSkill, sacrificeTarget, selectorChoices, selectorName, sides, skillList, stats, timing, usesSelector, zone,
} from './skills.mjs';

const json = JSON.stringify;
const $ = selector => document.querySelector(selector);
const durations = { permanent: '永久', end_of_combat: '本次战斗', end_of_round: '本轮' };
function enchantmentName({ duration, mods, flags: granted = [], inheritOnTransform, retaliation }) {
  const values = Object.entries(mods ?? {}).map(([key, value]) => key === 'direction'
    ? (value === -1 ? '左斜攻' : '右斜攻') : stats[key] + (value > 0 ? '+' : '') + value);
  if (retaliation) values.push('反伤' + retaliation);
  return durations[duration] + ' · ' + values.concat(granted.map(f => flags[f])).join(' ') +
    (inheritOnTransform ? '（扎根继承一层）' : '');
}

function confirmRemove(title, detail, remove) {
  const dialog = $('#remove');
  $('#removeTitle').textContent = '删除' + title + '？';
  $('#remove p').textContent = detail;
  dialog.returnValue = 'cancel';
  dialog.onclose = () => { if (dialog.returnValue === 'remove') remove(); };
  dialog.showModal();
}

export function renderSkills(panel, card, bundle, ui) {
  const { el, icon, field, textField, number, options, toggle, row, update, message } = ui;
  const { data, script } = card;
  const tokens = Object.fromEntries(Object.values(bundle.cards).filter(c => c.data.kind === 'minion' && !c.data.collectible)
    .map(c => [c.id, c.data.name.zh]));
  const enchantments = Object.fromEntries(Object.entries(bundle.enchantments).map(([id, ench]) => [id, enchantmentName(ench)]));
  const scope = { hero: data.kind === 'hero', spell: data.kind === 'spell', color: data.colors[0] };
  const collapsed = new Set(script.active && script.passive ? [script.passive] : []);
  const nodes = new Map();

  function button(text, symbol, className, click) {
    const btn = el('button', className);
    if (symbol) btn.innerHTML = icon(symbol);
    btn.append(text);
    btn.onclick = click;
    return btn;
  }

  function pick(title, choices, choose) {
    const dialog = $('#picker');
    $('#pickerTitle').textContent = title;
    $('#picker .choices').replaceChildren(...Object.entries(choices).map(([key, label]) =>
      button(label, null, 'action', () => dialog.close(key))));
    dialog.returnValue = 'cancel';
    dialog.onclose = () => { if (Object.hasOwn(choices, dialog.returnValue)) choose(dialog.returnValue); };
    dialog.showModal();
  }

  function trash(title, click) {
    const btn = button('', 'trash', 'trash', click);
    btn.title = '删除' + title;
    btn.setAttribute('aria-label', btn.title);
    return btn;
  }

  function redraw(focus) {
    const top = panel.scrollTop;
    draw();
    panel.scrollTop = top;
    update();
    const node = nodes.get(focus);
    node?.scrollIntoView({ block: 'nearest' });
    node?.querySelector('input, select')?.focus({ preventScroll: true });
  }

  function dropdown(label, value, choices, change) {
    const select = el('select');
    for (const [key, title] of Object.entries(choices)) select.add(new Option(title, key));
    select.value = value;
    select.title = choices[value] ?? '';
    select.onchange = () => {
      const error = change(select.value);
      if (error) { select.value = value; message(error); } else redraw();
    };
    return field(label, select);
  }

  function selector(label, obj, key, context, { empty, change } = {}) {
    const choices = empty ? { '': empty } : {};
    const list = selectorChoices(context, tokens);
    // Keep uncommon or hand-written selectors intact until explicitly replaced.
    if (obj[key]) list.push(obj[key]);
    for (const sel of list) choices[json(sel)] = selectorName(sel, tokens);
    return dropdown(label, json(obj[key]) ?? '', choices, value => {
      if (value) obj[key] = JSON.parse(value);
      else delete obj[key];
      change?.();
    });
  }

  function condition(panel, owner, context, optional = false) {
    const cond = owner.cond;
    const types = { 'cond.exists': '目标存在', 'cond.has_flag': '拥有状态', 'cond.is_kind': '单位类型' };
    if (optional) types[''] = '无额外条件';
    if (!cond || Object.hasOwn(types, cond.op)) {
      panel.append(dropdown('判断条件', cond?.op ?? '', types, op => {
        if (!op) { delete owner.cond; return; }
        owner.cond = { op, of: cond?.of ?? (context.target ? { op: 'sel.target' } : zone('enemy')) };
        if (op === 'cond.has_flag') owner.cond.flag = 'stunned';
        if (op === 'cond.is_kind') owner.cond.kind = 'hero';
      }));
    }
    if (cond) conditionFields(panel, cond, context);
  }

  function conditionFields(panel, cond, context) {
    if (cond.op === 'cond.and' || cond.op === 'cond.or') {
      panel.append(el('p', 'hint', cond.op === 'cond.or' ? '满足任一条件' : '满足全部条件'));
      for (const part of cond.of) conditionFields(panel, part, context);
    } else if (cond.op === 'cond.gt') {
      if (cond.l?.op === 'num.field' && typeof cond.r === 'number') panel.append(number('命中伤害大于', cond, 'r'));
      else panel.append(el('p', 'hint', '请在「效果脚本」中编辑数值比较条件。'));
    } else {
      const of = selector('判断对象', cond, 'of', context);
      if (cond.op === 'cond.has_flag') panel.append(row(of, options('具有状态', cond, 'flag', flags)));
      else if (cond.op === 'cond.is_kind')
        panel.append(row(of, options('单位类型', cond, 'kind', { hero: '英雄', minion: '小兵' })));
      else panel.append(of);
    }
  }

  function actionFields(box, action, context) {
    const amount = label => number(label, action, 'amount', 1);
    const target = () => context.on === 'struck_or_damaged'
      ? options('作用目标', action.target, 'side', { enemy: '敌方基地', friendly: '友方基地', both: '双方基地' })
      : selector('作用目标', action, 'target', context);
    switch (action.op) {
      case 'act.draw':
        box.append(number('抽牌数量', action, 'count', 1, null, null, 1));
        break;
      case 'act.restore_crystals': box.append(amount('魔力数量')); break;
      case 'act.drive':
        box.append(row(number('最多移动格数', action, 'max', 1), amount('每格正面伤害')),
          el('p', 'hint', '沿己方连续空格移动，起点不造成伤害。'));
        break;
      case 'act.mark_slot':
        box.append(amount('战前落星伤害'), el('p', 'hint', '目标离开后标记留在原格。空格时施放方抽1张。'));
        break;
      case 'act.bounce':
        if (context.on === 'minion_replacing') box.append(el('p', 'hint', '弹开被顶替的普通小兵。衍生小兵和吞噬不触发。'));
        else if (context.returnToSlot) box.append(el('p', 'hint', '弹开所选友方小兵。'));
        else box.append(target());
        break;
      case 'act.summon':
        if (action.placement === 'vacated' || action.placement === 'target_slot') {
          box.append(options('原位召唤一名衍生小兵', action, 'card', tokens));
          if (action.placement === 'target_slot') box.append(button('改为最左空格', null, 'action', () => {
            delete action.placement;
            redraw(action);
          }));
          break;
        }
        if (context.canReturnToSlot) box.append(button('在弹开小兵的原格召唤', null, 'action', () => {
          action.placement = 'target_slot';
          action.count = 1;
          redraw(action);
        }));
        box.append(row(options('衍生小兵', action, 'card', tokens),
          number('召唤数量', action, 'count', 1, null, action.placement === 'chosen' ? 1 : null)));
        if (context.pickSummonSlot) box.append(dropdown('召唤位置', action.placement ?? '',
          { '': '最左空格', chosen: '选择己方空格' }, key => {
            if (key) { action.placement = key; action.count = 1; } else delete action.placement;
          }));
        if (context.hero && context.on) box.append(dropdown('召唤位置', action.placement ?? '',
          { '': '最左空格', nearest: '离自己最近的空格' }, key => {
            if (key) action.placement = key; else delete action.placement;
          }));
        break;
      case 'act.copy_hero':
        box.append(el('p', 'hint', '选择己方空格，复制当前攻、甲、血及数值加成。分身是无技能英雄，沉默后仍在场。'));
        break;
      case 'act.rapid_deploy':
        box.append(options('重新部署时获得的魔咒', action, 'ench',
          Object.fromEntries(Object.entries(enchantments).filter(([id]) => bundle.enchantments[id].attachesTo === 'hero'))));
        break;
      case 'act.transform': box.append(options('变为衍生小兵', action, 'card', tokens)); break;
      case 'act.recruit': box.append(el('p', 'hint', '牺牲第一目标，将第二目标收编到牺牲小兵的原格。')); break;
      case 'act.devour':
        box.append(el('p', 'hint', '所选友军阵亡。吞噬者获得它当时的攻击力和剩余生命值，不继承护甲。'));
        break;
      case 'act.sacrifice':
        box.append(el('p', 'hint', '所选友军阵亡。后续伤害可以使用它牺牲前的攻击力。'));
        if (context.needsSacrifice)
          box.append(el('p', 'hint', '如需替换或删除牺牲，请先更改后续效果中依赖牺牲的伤害方式。'));
        break;
      case 'act.remove_copy': box.append(el('p', 'hint', '移除所选友方分身。分身不会阵亡或返回泉水。')); break;
      case 'act.transfer_damage':
        box.append(number('接过伤势的上限', action, 'amount', 1, null, 3),
          el('p', 'hint', '可跳过。选择受伤的友方英雄，再选择接过的伤势点数。'));
        break;
      case 'act.charge': box.append(number('雷能上限', action, 'max', 1)); break;
      case 'act.chain_hit': box.append(amount('每格伤害'), el('p', 'hint', '雷能决定额外格数。选定方向后耗尽雷能，空格阻断。')); break;
      case 'act.move_to': {
        const positions = { 'slot.first_empty': '最左空格' };
        if (context.hero && context.play && context.target) positions['slot.opposite'] = '目标正面';
        if (context.pickSlot) positions['slot.chosen'] = '选择己方空格';
        box.append(dropdown('移动位置', action.to.op, positions, op => {
          if (op === 'slot.chosen') action.target = { op: 'sel.self' };
          action.to = op === 'slot.first_empty' ? { op, side: 'friendly' } :
            op === 'slot.opposite' ? { op, of: { op: context.chosen ? 'sel.chosen' : 'sel.target' } } : { op };
        }));
        if (action.to.op !== 'slot.chosen') box.append(target());
        if (action.to.op === 'slot.opposite') box.append(selector('正面对应单位', action.to, 'of', context));
        break;
      }
      case 'act.hit': {
        const formula = action.amount?.op;
        const modes = damageModes(context);
        if (Object.keys(modes).length > 1) box.append(dropdown('伤害方式', formula ?? 'fixed', modes, key => {
          action.amount = key === 'fixed' ? 1 : { op: key };
        }));
        box.append(formula ? target() : row(target(), amount('伤害')), toggle('透甲', !!action.piercing,
          on => { if (on) action.piercing = true; else delete action.piercing; }));
        if (action.target?.op === 'sel.opposite' && action.target.fallbackBase)
          box.append(el('p', 'hint', `${selectorName(action.target.of, tokens)}各打正面。每个无人防守的正面都单独命中基地一次。`));
        break;
      }
      case 'act.heal': box.append(row(target(), amount('治疗量'))); break;
      case 'act.shift': box.append(row(target(), number('移动格数（左负右正）', action, 'delta'))); break;
      case 'act.refresh_skill':
        box.append(row(target(), dropdown('冷却方式', 'amount' in action ? 'reduce' : 'reset',
          { reduce: '加速（缩短冷却）', reset: '刷新（清零冷却）' }, value => {
            if (value === 'reset') delete action.amount; else action.amount = 1;
          })));
        if ('amount' in action) box.append(amount('加速轮数'));
        break;
      case 'act.buff': {
        if (!context.roundBuff) {
          box.append(target(), options('魔咒', action, 'ench', enchantments));
          break;
        }
        const allMinions = () => json(action.target) === json({ op: 'sel.filter', of: zone('friendly'), kind: 'minion' }) &&
          bundle.enchantments[action.ench].duration === 'end_of_round';
        const reset = () => { if (!allMinions()) delete action.includeEntering; };
        box.append(selector('作用目标', action, 'target', context, { change: reset }),
          dropdown('魔咒', action.ench, enchantments, key => { action.ench = key; reset(); }));
        if (allMinions()) box.append(toggle('包括本轮后续入场的小兵', !!action.includeEntering,
          on => { if (on) action.includeEntering = true; else delete action.includeEntering; }));
        break;
      }
      case 'act.set_flag':
        box.append(row(target(), options('状态', action, 'flag', { stunned: flags.stunned, divine_shield: flags.divine_shield })),
          toggle('赋予状态（关闭则移除）', action.value, value => { action.value = value; }));
        break;
      case 'act.set_tag':
        box.append(row(target(), dropdown('攻击方向', action.value, { '-1': '左斜攻', 0: '正面', 1: '右斜攻' },
          value => { action.value = Number(value); })));
        break;
      case 'act.swap':
        box.append(row(selector('第一单位', action, 'a', context), selector('第二单位', action, 'b', context)));
        break;
      case 'act.strike': case 'act.duel':
        box.append(row(selector('攻击者', action, 'attacker', context), target()));
        break;
      case 'act.strike_units':
        box.append(el('p', 'hint', '整组友军按当前方向各攻击一次。晕眩、攻击为0或只能直攻基地的单位不会出手。'));
        break;
      case 'act.when':
        condition(box, action, context);
        effects(box, action, 'then', { ...context, play: false, support: false }, '满足时');
        effects(box, action, 'else', { ...context, play: false, support: false }, '否则');
        break;
      case 'act.support': {
        const colors = { ...sides };
        delete colors[scope.color];
        box.append(options('援色', action, 'color', colors));
        effects(box, action, 'do', { ...context, play: false, support: false }, '援色生效时');
        break;
      }
      default:
        if (action.target) box.append(target());
    }
  }

  function effects(container, owner, key, context, title = '效果') {
    const list = owner[key] ?? [];
    const first = list[0]?.op === 'act.select_target' ? 1 : 0;
    if (first) {
      container.append(selector('第二目标范围', list[0], 'from', context));
      context = { ...context, chosen: true };
    }
    const allowed = allowedActions({ ...context, first: false,
      support: context.support && !list.some(a => a.op === 'act.support') });
    const following = list[0]?.op === 'act.sacrifice' ? { ...context, sacrificed: true } : context;
    const heading = el('h4', '', title);
    const returnToSlot = list[1]?.placement === 'target_slot';
    const single = ['self_died', 'minion_replacing'].includes(context.on) || list[0]?.placement === 'vacated' ||
      returnToSlot || ['act.copy_hero', 'act.drive', 'act.mark_slot', 'act.transfer_damage', 'act.strike_units'].includes(list[0]?.op);
    if (!single) heading.append(button('添加效果', 'add', 'add', () =>
      pick('添加效果', Object.fromEntries(allowed.map(op => [op, actions[op]])), op => {
        const action = newAction(op, following, bundle);
        (owner[key] ??= []).push(action);
        redraw(action);
      })));
    container.append(heading);
    for (let i = first; i < list.length; i++) {
      const action = list[i], box = el('div', 'effect');
      const step = i === 0 ? context : following;
      const needsSacrifice = action.op === 'act.sacrifice' && usesSelector(list, 'num.sacrificed_attack');
      nodes.set(action, box);
      const bar = el('div', 'effect-bar');
      const type = el('select');
      const choices = i === 0 ? allowedActions({ ...context, first: true,
        copyHero: key === 'play' && owner === script.active && !owner.target && list.length === 1,
        singleSkill: key === 'play' && owner === script.active && list.length === 1,
        singleSpell: scope.spell && key === 'play' && owner === script && list.length === 1,
        support: context.support && !list.some(a => a.op === 'act.support') }) : allowed;
      type.setAttribute('aria-label', '效果类型 ' + (i + 1 - first));
      for (const [op, name] of Object.entries(actions))
        if (op === action.op || choices.includes(op) &&
            !(list.length > 1 && (context.on === 'unit_moved' && op === 'act.summon' || op === 'act.transfer_damage')))
          type.add(new Option(name, op));
      type.value = action.op;
      type.disabled = needsSacrifice || (returnToSlot && i === 0);
      const grouped = key === 'play' && i === 0 && groupPlay(owner);
      type.onchange = () => {
        const next = newAction(type.value, step, bundle);
        const replace = () => {
          const victim = sacrificeTarget(next.op);
          if (victim) owner.target = victim;
          else if (next.op === 'act.mark_slot') owner.target = zone('enemy');
          else if (next.op === 'act.strike_units') owner.target = structuredClone(next.target);
          else if (action.target && next.target && !next.attacker &&
              !['act.chain_hit', 'act.transform', 'act.recruit', 'act.remove_copy', 'act.transfer_damage'].includes(next.op))
            next.target = action.target;
          if (next.op === 'act.remove_copy')
            owner.target = { op: 'sel.filter', of: zone('friendly'), card: 'PF1_HERO_MIRROR', copy: true };
          if (next.op === 'act.transfer_damage')
            owner.target = { op: 'sel.filter', of: zone('friendly'), kind: 'hero', damaged: true };
          if (next.placement === 'vacated') owner.filter = { target: { op: 'sel.self' } };
          if (grouped && (!next.target || next.attacker)) delete owner.target;
          list[i] = next;
          redraw(next);
        };
        if (action.then || action.do) {
          type.value = action.op;
          confirmRemove('原有效果', '切换类型会移除「' + actions[action.op] + '」中的所有效果。', replace);
        } else replace();
      };
      bar.append(el('span', '', String(i + 1 - first).padStart(2, '0')), type);
      if (!needsSacrifice && !(returnToSlot && i === 0) && (list.length - first > 1 || key === 'else')) {
        bar.append(trash('效果', () => confirmRemove('效果', '移除「' + actions[action.op] + '」及其参数。', () => {
          list.splice(i, 1);
          if (!list.length) delete owner[key];
          if (grouped && !groupPlay(owner)) delete owner.target;
          redraw();
        })));
      }
      box.append(bar);
      actionFields(box, action, { ...step, needsSacrifice, returnToSlot,
        canReturnToSlot: scope.spell && key === 'play' && owner === script && list.length === 2 && i === 1 &&
          list[0].op === 'act.bounce' && list[0].target?.op === 'sel.target' && owner.target?.kind === 'minion' &&
          json(owner.target.of) === json(zone('friendly')),
        roundBuff: scope.spell && key === 'play' && owner === script && !owner.target,
        pickSummonSlot: scope.spell && key === 'play' && owner === script && !owner.target && i === 0,
        pickSlot: scope.hero && key === 'play' && owner === script.active && !owner.target && i === 0 });
      if (grouped) {
        const target = box.querySelector('[aria-label="作用目标"]');
        if (target) {
          target.disabled = true;
          target.title = '与整组施放范围同步';
        }
      }
      container.append(box);
    }
  }

  function play(box, skill, hero) {
    if (skill.chooseOne) {
      skill.chooseOne.forEach((branch, index) => {
        const part = el('div', 'branch');
        part.append(textField('选项 ' + (index + 1), branch.text, 'zh'));
        effects(part, branch, 'play', { ...scope, play: true });
        box.append(part);
      });
      return;
    }
    const first = skill.play[0];
    const group = groupPlay(skill);
    const strikeUnits = first.op === 'act.strike_units';
    const modes = strikeUnits ? {} : { auto: first.to?.op === 'slot.chosen' || first.placement === 'chosen' ? '选择己方空格' : '自动结算',
      single: '选择单个目标', double: '选择两个目标' };
    if (first.target && first.op !== 'act.strike' && first.op !== 'act.duel') modes.group = '作用于整组';
    if (first.op === 'act.select_target') delete modes.auto;
    const current = first.op === 'act.select_target' ? 'double' : group ? 'group' : skill.target ? 'single' : 'auto';
    const mode = dropdown('施放方式', current, modes, value => changeTargetMode(skill, value));
    if (sacrificeTarget(first.op) || first.op === 'act.mark_slot' || skill.play[1]?.placement === 'target_slot') {
      box.append(el('p', 'hint', '选择单个目标 · ' + selectorName(skill.target, tokens)));
    } else if (skill.target) {
      const sameRange = first.from?.op === 'sel.minus' && first.from.exclude?.op === 'sel.target' &&
        json(first.from.of) === json(skill.target);
      const range = selector(group ? '整组范围' : '可选范围', skill, 'target', { ...scope, strikeUnits }, {
        change: () => {
          if (group) first.target = structuredClone(skill.target);
          if (sameRange) first.from.of = structuredClone(skill.target);
        },
      });
      box.append(row(mode, range));
      if (!group && !usesSelector(skill.play, 'sel.target'))
        box.append(el('p', 'hint', '要对选中的单位生效，请把作用目标设为「所选目标」。'));
      if (current === 'double' && !usesSelector(skill.play, 'sel.chosen'))
        box.append(el('p', 'hint', '下方效果还没有使用「第二目标」。'));
    } else box.append(mode);
    effects(box, skill, 'play', { ...scope, play: true, support: !hero, target: !!skill.target && !group });
  }

  function triggers(box, rule, intercept) {
    const on = intercept ? 'struck' : rule.on;
    const context = { ...scope, on, intercept, counter: rule.limit ? 'round' : rule.counter };
    const times = { ...timing };
    if (!scope.hero) { delete times.self_died; delete times.minion_replacing; }
    const vacated = rule.do?.[0]?.placement === 'vacated';
    if (intercept) box.append(el('p', 'hint', '取消符合条件的伤害，再执行以下状态变化。'));
    else box.append(dropdown('触发时机', on, times, value => {
      if ([on, value].some(key => key === 'self_died' || key === 'minion_replacing')) {
        confirmRemove('原有效果', '切换此触发时机会替换原先的效果和条件。', () => {
          for (const key of ['filter', 'cond', 'limit', 'counter', 'counterStart', 'cooldown']) delete rule[key];
          rule.on = value;
          if (value === 'spell_resolved') rule.filter = { target: { op: 'sel.controller' } };
          if (value === 'minion_replacing') {
            rule.limit = 1;
            rule.filter = { target: zone('friendly') };
          }
          const op = value === 'minion_replacing' ? 'act.bounce' :
            value === 'self_died' ? 'act.rapid_deploy' : buffOnly(value) ? 'act.buff' : 'act.hit';
          rule.do = [newAction(op, { ...scope, on: value }, bundle)];
          redraw(rule);
        });
        return;
      }
      if (vacated) return '请先将原位召唤改为附魔。';
      if (usesSelector(rule.do, 'act.charge')) return '请先移除积蓄雷能。';
      if (context.counter || rule.cooldown && !['spell_resolved', 'unit_moved'].includes(value))
        return '请先取消计数或冷却限制。';
      if (buffOnly(value) && rule.do.some(a => a.op !== 'act.buff')) {
        return '移动和晕眩时只能附魔。请先把效果改为「附魔」。';
      }
      if (value === 'struck_or_damaged' && rule.do.some(a =>
        a.op !== 'act.hit' || a.target?.op !== 'sel.zone' || a.target.zone !== 'base'))
        return '请先将效果改为对基地造成伤害，避免递归触发。';
      if (!hitTiming(value) && (usesSelector(rule, 'sel.event', 'source') || usesSelector(rule, 'num.field') ||
          !buffOnly(value) && value !== 'spell_resolved' && usesSelector(rule, 'sel.event'))) {
        return '现有效果引用了原事件，请先更改判断对象或作用目标。';
      }
      rule.on = value;
      if (hitTiming(value) && hitTiming(on)) return;
      if (rule.filter && !hitTiming(value)) delete rule.filter.source;
      if (value === 'spell_resolved') rule.filter = { target: { op: 'sel.controller' } };
      else if (!buffOnly(value) || on === 'spell_resolved') delete rule.filter;
    }));
    if (scope.hero && ['spell_resolved', 'unit_moved', 'self_died', 'minion_replacing'].includes(on)) {
      const limits = { '': '每次触发' };
      if (on === 'minion_replacing') limits.limit = '每轮限制次数';
      else limits.cooldown = '触发后冷却';
      if (on === 'spell_resolved') {
        limits.limit = '每轮限制次数';
        limits.match = '整场累计，不限次数';
        limits.matchCooldown = '整场累计，触发后冷却';
      }
      const key = rule.limit ? 'limit' : rule.counter && rule.cooldown ? 'matchCooldown'
        : rule.cooldown ? 'cooldown' : rule.counter ?? '';
      const select = dropdown('触发方式', key, limits, value => changeTriggerMode(rule, value));
      if (rule.cooldown) box.append(row(select, number('冷却轮数', rule, 'cooldown', 1)));
      else if (rule.limit) box.append(row(select, number('每轮上限', rule, 'limit', 1)));
      else box.append(select);
      if (rule.counter === 'match') box.append(number('整场计数初始值', rule, 'counterStart', 0));
    }
    if (vacated) box.append(el('p', 'hint', '只在自身移至空格时触发，换位不消耗次数。'));
    else if (hitTiming(on) || buffOnly(on) || on === 'spell_resolved' || on === 'combat_began') {
      const filter = rule.filter ?? {};
      function filterField(label, key) {
        return selector(label, filter, key, { ...scope, player: ['spell_resolved', 'combat_began'].includes(on) }, { empty: '不限', change: () => {
          if (Object.keys(filter).length) rule.filter = filter; else delete rule.filter;
        } });
      }
      if (hitTiming(on)) box.append(row(filterField('来源', 'source'), filterField('命中目标', 'target')));
      else box.append(filterField(on === 'spell_resolved' ? '施法方' : on === 'combat_began' ? '让过并战斗的一方' : '事件目标', 'target'));
    }
    if (on !== 'self_died') condition(box, rule, context, true);
    effects(box, rule, intercept ? 'then' : 'do', context);
  }

  function aura(box, rule) {
    box.append(selector('灵气范围', rule, 'affects', scope));
    const mods = rule.mods ?? {};
    const values = row();
    for (const [key, label] of Object.entries(stats)) {
      const mod = number(label, mods, key, key === 'armor' ? 0 : null);
      mod.querySelector('input').addEventListener('input', () => {
        if (mods[key] === 0) delete mods[key];
        if (Object.keys(mods).length) rule.mods = mods; else delete rule.mods;
        update();
      });
      values.append(mod);
    }
    box.append(values);
    const toggles = el('div', 'toggles');
    for (const key of ['feeble', 'divine_shield', 'stunned', 'quickstrike', 'hero_crit']) {
      toggles.append(toggle(flags[key], rule.flags?.includes(key), on => {
        const flags = new Set(rule.flags);
        if (on) flags.add(key); else flags.delete(key);
        if (flags.size) rule.flags = [...flags]; else delete rule.flags;
      }));
    }
    box.append(toggles);
  }

  function section(entry) {
    const { key, title, rule } = entry;
    const section = el('details', 'skill');
    nodes.set(rule, section);
    section.open = !collapsed.has(rule);
    section.ontoggle = () => {
      if (section.open) collapsed.delete(rule); else collapsed.add(rule);
    };
    const summary = el('summary');
    const sub = el('span', 'skill-sub');
    const label = () => {
      if (key === 'active' || key === 'passive') return rule.name;
      if (key === 'triggers') return timing[rule.on];
      if (key === 'auras') return selectorName(rule.affects, tokens);
      if (key === 'intercepts') return '取消命中';
      return rule.chooseOne ? '选择分支' : rule.play.map(a => actions[a.op]).join(' · ');
    };
    sub.textContent = label();
    summary.innerHTML = icon('next');
    summary.append(el('b', '', title), sub, trash(title, event => {
      event.preventDefault();
      confirmRemove(title, '将移除「' + (label() || title) + '」和其中的全部效果。保存卡牌后生效。', () => {
        removeSkill(script, entry);
        redraw();
      });
    }));
    const body = el('div', 'skill-body');
    section.append(summary, body);
    if (key === 'passive' || key === 'active') {
      const name = textField(title + '名称', rule, 'name');
      name.oninput = () => { sub.textContent = label(); };
      body.append(name, textField(title + '说明', rule, 'text'));
    }
    if (key === 'active') {
      body.append(row(number('技能费用', rule, 'cost', 1, 'cost', 10), number('冷却轮数', rule, 'cooldown', 1)),
        toggle('快速施法', !!rule.quick, on => { if (on) rule.quick = true; else delete rule.quick; }));
      play(body, rule, true);
    } else if (key === 'play') play(body, rule, false);
    else if (key === 'auras' || rule.auras) aura(body, rule.auras?.[0] ?? rule);
    else triggers(body, rule.triggers?.[0] ?? rule, key === 'intercepts');
    return section;
  }

  function draw() {
    nodes.clear();
    const entries = skillList(card);
    const choices = availableSkills(card);
    const heading = el('h3', '', '卡牌技能 · ' + entries.length);
    if (Object.keys(choices).length) heading.append(button('添加技能', 'add', 'action add', () =>
      pick('添加技能', choices, key => {
        const skill = addSkill(card, key);
        collapsed.delete(skill);
        redraw(skill);
      })));
    const hint = !data.collectible && data.kind === 'minion' ? '衍生小兵不能添加技能，可在「卡牌属性」调整初始状态。'
      : data.kind === 'hero' ? '主动和被动各限一个，可留空。请同步检查技能说明和卡面文案。'
      : '效果按顺序结算。修改技能后，请同步检查卡面文案。';
    panel.replaceChildren(heading, el('p', 'hint', hint));
    if (!entries.length && data.collectible) panel.append(el('div', 'no-skills', '暂无技能'));
    for (const entry of entries) panel.append(section(entry));
  }
  draw();
}
