import { changes } from './changes.mjs';

export class RequestError extends Error {
  constructor(status, message) {
    super(message);
    this.status = status;
  }
}

const conflict = () => new RequestError(409, '这条建议在别处有变动。草稿已保留，请核对最新建议后再编辑。');
const object = value => value !== null && typeof value === 'object' && !Array.isArray(value);
const text = value => typeof value === 'string' && value.trim() && value.length <= 120 && !/[\r\n]/.test(value);
const integer = (value, min) => Number.isSafeInteger(value) && value >= min && value <= 2147483647;
const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);

function check(ok, message) {
  if (!ok) throw new RequestError(422, message);
}

function only(value, keys) {
  check(Object.keys(value).every(key => keys.includes(key)), '卡牌中包含不支持的字段。');
}

// Suggestions may describe new rules, so validate editor structure here.
// Applying one still needs the local game's full ir-validate run.
function checkScript(value, depth = 0) {
  check(depth <= 32, '效果脚本嵌套过深。');
  if (typeof value === 'number') check(Number.isFinite(value), '脚本数值超出范围。');
  if (!value || typeof value !== 'object') return;
  for (const [key, child] of Object.entries(value)) {
    check(!['__proto__', 'constructor', 'prototype'].includes(key), '效果脚本包含无效字段。');
    if (['play', 'triggers', 'auras', 'intercepts', 'chooseOne'].includes(key))
      check(Array.isArray(child) && child.every(object), key + ' 应为对象数组。');
    if (['passive', 'active'].includes(key))
      check(object(child) && text(child.name) && text(child.text), '英雄技能需要名称和说明。');
    checkScript(child, depth + 1);
  }
}

function proposal({ card, description, note }, original) {
  const base = original.card;
  check(object(card) && card.id === base.id && object(card.data) && object(card.script),
    '请提交同一 ID 的完整卡牌。');
  const data = card.data;
  only(card, ['id', 'data', 'script', 'set']);
  only(data, [...Object.keys(base.data), 'flags', 'quick']);
  check(object(data.name) && text(data.name.zh) && text(data.name.en), '中英文卡名不能为空或换行。');
  only(data.name, ['zh', 'en']);
  check(['pf1', 'breakthrough', 'alliance', 'rising', 'greyroad'].includes(card.set) &&
    ['common', 'rare', 'epic', 'legendary'].includes(data.rarity), '请检查卡集和稀有度。');
  for (const key of ['kind', 'colors', 'collectible', 'art', 'hero'])
    check(same(base.data[key], data[key]), '无法更改卡牌类型、阵营、所属英雄或原画。');
  if (data.kind === 'hero') check(text(data.theme), '英雄主题不能为空。');
  if (data.collectible) check(integer(data.cost, 0), '费用应为非负整数。');
  if (data.quick !== undefined)
    check(data.collectible && data.cost > 0 && typeof data.quick === 'boolean', '快速施法要求费用大于 0。');
  if (!data.collectible && data.kind === 'minion')
    check(!Object.keys(card.script).length, '衍生小兵不能带技能。');
  if (base.data.tags) {
    const tags = data.tags;
    check(object(tags) && integer(tags.atk, 0) && integer(tags.health, 1) &&
      (tags.armor === undefined || integer(tags.armor, 0)) &&
      (tags.direction === undefined || [-1, 0, 1].includes(tags.direction)), '请检查攻击、护甲、生命和攻击方向。');
    only(tags, ['atk', 'health', 'armor', 'direction']);
  } else check(data.tags === undefined, '法术没有战斗属性。');
  if (data.flags !== undefined)
    check(data.kind === 'minion' && Array.isArray(data.flags) &&
      data.flags.every(flag => flag === 'taunt' || flag === 'feeble' || (!data.collectible && flag === 'fleeting')),
    '小兵状态无效。');
  check(text(description) && description.length <= 18, '卡面文案须为 1 至 18 个字符，不能换行。');
  check(typeof note === 'string' && note.length <= 2000, '建议说明不能超过 2000 字。');
  checkScript(card.script);
  if (base.data.text) data.text = { ...base.data.text, zh: description };
  else delete data.text;
  const proposed = { card, description };
  check(note.trim() || changes(original, proposed).length, '请填写建议说明或修改卡牌。');
  return proposed;
}

function unpack(row) {
  return {
    cardId: row.card_id, version: row.version, bundleId: row.bundle_id,
    updatedAt: row.updated_at, note: row.note, status: row.status,
    original: JSON.parse(row.original), proposed: JSON.parse(row.proposed),
  };
}

export async function listSuggestions(db) {
  const { results } = await db.prepare(`SELECT * FROM suggestions
    ORDER BY status = 'done', updated_at DESC, card_id`).all();
  return results.map(unpack);
}

export async function saveSuggestion(db, catalog, id, input) {
  const { bundle, descriptions, revision } = catalog;
  if (!Object.hasOwn(bundle.cards, id)) throw new RequestError(404, '找不到这张卡。');
  if (input.revision !== revision) throw new RequestError(409, '项目卡表已更新。请刷新后再编辑。');

  let original = { card: bundle.cards[id], description: descriptions[id] };
  let bundleId = bundle.bundleId;
  if (input.version !== null) {
    const row = await db.prepare('SELECT * FROM suggestions WHERE card_id = ?').bind(id).first();
    if (!row || row.version !== input.version) throw conflict();
    original = JSON.parse(row.original);
    bundleId = row.bundle_id;
  }
  const proposed = proposal(input, original);
  const note = input.note.trim();
  const updatedAt = new Date().toISOString();
  const version = crypto.randomUUID();
  // Compare and write in one SQL statement, including the first save and a
  // concurrent deletion. A new UUID on re-creation invalidates older tabs.
  const result = input.version === null
    ? await db.prepare(`INSERT INTO suggestions (card_id, version, bundle_id, original, proposed, note, updated_at)
        VALUES (?, ?, ?, ?, ?, ?, ?) ON CONFLICT(card_id) DO NOTHING`)
      .bind(id, version, bundleId, JSON.stringify(original), JSON.stringify(proposed), note, updatedAt).run()
    : await db.prepare(`UPDATE suggestions SET version = ?, proposed = ?, note = ?, updated_at = ?, status = 'pending'
        WHERE card_id = ? AND version = ?`)
      .bind(version, JSON.stringify(proposed), note, updatedAt, id, input.version).run();
  if (!result.meta.changes) throw conflict();
  return { cardId: id, version, bundleId, original, proposed, note, updatedAt, status: 'pending' };
}

export async function setSuggestionStatus(db, id, input) {
  only(input, ['version', 'status']);
  if (typeof input.version !== 'string') throw conflict();
  check(['pending', 'done'].includes(input.status), '建议状态无效。');
  // Reviewing a saved suggestion must not rebase or rewrite the proposal.
  const row = await db.prepare(`UPDATE suggestions SET status = ?, version = ?
    WHERE card_id = ? AND version = ? RETURNING *`)
    .bind(input.status, crypto.randomUUID(), id, input.version).first();
  if (!row) throw conflict();
  return unpack(row);
}

export async function deleteSuggestion(db, id, version) {
  if (typeof version !== 'string') throw conflict();
  const result = await db.prepare('DELETE FROM suggestions WHERE card_id = ? AND version = ?').bind(id, version).run();
  if (!result.meta.changes) throw conflict();
}
