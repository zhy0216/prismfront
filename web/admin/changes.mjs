// Paths are relative to one {card, description} snapshot. Keep the field path
// for tooling and give reviewers a readable label for common editor fields.
const labels = {
  description: '卡面文案', 'card.set': '所属卡集', 'card.data.name.zh': '中文名',
  'card.data.name.en': '英文名', 'card.data.theme': '主题', 'card.data.cost': '费用',
  'card.data.rarity': '稀有度', 'card.data.quick': '快速施法', 'card.data.flags': '状态',
  'card.data.tags.atk': '攻击', 'card.data.tags.health': '生命', 'card.data.tags.armor': '护甲',
  'card.data.tags.direction': '攻击方向',
};
const terms = {
  active: '主动技能', passive: '被动技能', play: '出牌效果', chooseOne: '分支', target: '目标',
  name: '名称', text: '说明', cost: '费用', cooldown: '冷却', quick: '快速施法', auras: '灵气',
  triggers: '触发技能', intercepts: '伤害拦截', do: '效果', amount: '数值', count: '数量',
  op: '操作', on: '触发时机', mods: '属性', atk: '攻击', health: '生命', armor: '护甲',
};
const values = {
  'card.set': { pf1: '基础', breakthrough: '破阵', alliance: '三色联动', rising: '新秀', greyroad: '灰路烽火' },
  'card.data.rarity': { common: '普通', rare: '稀有', epic: '史诗', legendary: '传说' },
  'card.data.tags.direction': { '-1': '左斜攻', 0: '正面', 1: '右斜攻' },
};
const flags = { taunt: '嘲讽', feeble: '虚弱', fleeting: '战斗结束时消散' };

function label(path) {
  if (Object.hasOwn(labels, path)) return labels[path];
  return path.replace(/^card\.script\./, '').split('.').map(part => {
    if (/^\d+$/.test(part)) return '#' + (Number(part) + 1);
    return Object.hasOwn(terms, part) ? terms[part] : part;
  }).join(' · ');
}

export function display(path, value) {
  if (value === undefined) {
    if (path === 'card.data.quick') return '否';
    if (path === 'card.data.tags.armor') return '0';
    if (path === 'card.data.tags.direction') return '正面';
    return '无';
  }
  if (path === 'card.data.flags') return value.map(flag => flags[flag] ?? flag).join('、') || '无';
  if (values[path] && Object.hasOwn(values[path], value)) return values[path][value];
  if (typeof value === 'boolean') return value ? '是' : '否';
  return typeof value === 'string' ? value : JSON.stringify(value);
}

export function changes(original, proposed) {
  const fields = [];
  function visit(path, before, after) {
    // The editable description is also mirrored in data.text on newer cards.
    if (before === after || path === 'card.data.text') return;
    if (before && after && typeof before === 'object' && typeof after === 'object' &&
        Array.isArray(before) === Array.isArray(after) && path !== 'card.data.flags') {
      const keys = new Set([...Object.keys(before), ...Object.keys(after)]);
      for (const key of keys) visit(path ? path + '.' + key : key,
        Object.hasOwn(before, key) ? before[key] : undefined,
        Object.hasOwn(after, key) ? after[key] : undefined);
    } else if (JSON.stringify(before) !== JSON.stringify(after)) {
      fields.push({ path, label: label(path), before, after });
    }
  }
  visit('', original, proposed);
  return fields;
}
