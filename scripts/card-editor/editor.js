const $ = selector => document.querySelector(selector);
const colors = { red: '燎火汗庭', green: '翠冠议会', blue: '折光学府' };
const kinds = { hero: '英雄', minion: '随从', spell: '法术', token: '衍生随从' };
const rarities = { common: '普通', rare: '稀有', epic: '史诗', legendary: '传说' };
const sets = { pf1: '基础', breakthrough: '破阵', alliance: '三色联动' };
const kind = data => data.kind === 'minion' && !data.collectible ? 'token' : data.kind;
const pretty = value => JSON.stringify(value, null, 2);
const icon = name => '<svg aria-hidden="true"><use href="#i-' + name + '"/></svg>';
const words = new Intl.Segmenter('zh-CN', { granularity: 'word' });

let snapshot, cards, sorted, visible = [], color = '';
let draft, description, invalidScript = false, saving = false;
const original = () => cards[draft.id];
const signature = card => cards[card.data.hero]?.data.signature === card.id;
const changed = () => draft && (invalidScript || description !== snapshot.descriptions[draft.id] ||
  JSON.stringify(draft) !== JSON.stringify(original()));

function el(tag, className, text) {
  const node = document.createElement(tag);
  if (className) node.className = className;
  if (text != null) node.textContent = text;
  return node;
}

function painting(id, { preview = false, lazy = false } = {}) {
  const { atlas, columns, index, illustration } = snapshot.art[id];
  const img = el('img', 'crop');
  img.alt = '';
  img.loading = lazy ? 'lazy' : 'eager';
  if (preview && illustration) {
    img.src = illustration;
    return img;
  }
  // CardLibrary trims four source pixels from each edge of a square cell.
  img.style.opacity = '0';
  img.onload = () => {
    const cell = img.naturalWidth / columns;
    const scale = 100 / (cell - 8);
    img.style.width = img.naturalWidth * scale + '%';
    img.style.left = -(index % columns * cell + 4) * scale + '%';
    img.style.top = -(Math.floor(index / columns) * cell + 4) * scale + '%';
    img.style.opacity = '';
  };
  img.src = '/assets/cards/' + atlas + '.png';
  return img;
}

function catalog(data) {
  snapshot = { ...snapshot, ...data };
  cards = data.bundle.cards;
  sorted = Object.values(cards).sort((a, b) => {
    const rank = c => Object.keys(colors).indexOf(c.data.colors[0]) * 3 +
      (c.data.collectible ? 0 : c.data.kind === 'hero' ? 1 : 2);
    return rank(a) - rank(b) || a.id.localeCompare(b.id);
  });
  heroOptions();
  filter();
}

function heroOptions() {
  const select = $('#hero');
  const previous = select.value;
  select.length = 1;
  for (const { id, data } of sorted)
    if (data.kind === 'hero' && (!color || data.colors[0] === color)) select.add(new Option(data.name.zh, id));
  select.value = previous;
  if (select.selectedIndex < 0) select.selectedIndex = 0;
}

function filter() {
  if (!cards) return;
  const query = $('#query').value.trim().toLowerCase();
  const type = $('#type').value, hero = $('#hero').value;
  const rows = [];
  visible = [];
  for (const card of sorted) {
    const { id, data } = card;
    if (color && data.colors[0] !== color) continue;
    if (type && (type === 'signature' ? !signature(card) : type !== kind(data))) continue;
    if (hero && data.hero !== hero && id !== hero) continue;
    if (query && ![id, data.name.zh, data.name.en, snapshot.descriptions[id], cards[data.hero]?.data.name.zh,
      card.script.active?.name, card.script.passive?.name, sets[card.set], rarities[data.rarity]]
      .some(value => value?.toLowerCase().includes(query))) continue;

    visible.push(id);
    const row = el('button', 'item');
    row.dataset.id = id;
    row.dataset.color = data.colors[0];
    const thumb = el('span', 'thumb');
    thumb.append(painting(id, { lazy: true }));
    const label = el('span', 'label');
    label.append(el('b', '', data.name.zh), el('small', '', kinds[kind(data)] + '  ·  ' + id));
    row.append(thumb, label);
    if (data.collectible) row.append(el('span', 'price', data.cost));
    rows.push(row);
  }
  $('#total').textContent = visible.length;
  $('#empty').hidden = rows.length > 0;
  $('#list').replaceChildren(...rows);
  markSelection(false);
}

function markSelection(scroll) {
  const index = visible.indexOf(draft?.id);
  $('#list [aria-current]')?.removeAttribute('aria-current');
  if (index >= 0) {
    const row = $('#list').children[index];
    row.setAttribute('aria-current', 'true');
    if (scroll) row.scrollIntoView({ block: 'nearest' });
  }
  $('#prev').disabled = $('#next').disabled = !visible.length || (index >= 0 && visible.length === 1);
  $('#position').textContent = (index < 0 ? '–' : index + 1) + ' / ' + visible.length;
}

function preview() {
  const compare = $('#compare').getAttribute('aria-pressed') === 'true';
  const { id, data, script } = compare ? original() : draft;
  $('#name').textContent = data.name.zh || '未命名';
  $('#name').style.fontSize = Math.min(9, 80 / Math.max(1, data.name.zh.length)) + 'cqw';
  $('.kind span').textContent = kinds[kind(data)] + '  ·  ' + rarities[data.rarity];
  // Let the browser balance the lines without splitting terms like 敌军.
  const text = el('span');
  for (const { segment } of words.segment(compare ? snapshot.descriptions[id] : description))
    text.append(el('span', 'word', segment));
  $('#text').replaceChildren(text);
  $('#cost').hidden = !data.collectible;
  $('#cost').textContent = data.cost ?? '–';
  const badges = [];
  if (data.quick) badges.push('迅捷');
  if (data.tags?.direction) badges.push(data.tags.direction < 0 ? '左斜攻' : '右斜攻');
  if (signature(draft)) badges.push('招牌');
  for (const flag of data.flags || []) badges.push(flag === 'feeble' ? '羸弱' : '入场嘲讽');
  const support = Array.isArray(script.play) && script.play.find(action => action?.op === 'act.support');
  if (support) badges.push(({ red: '红', green: '绿', blue: '蓝' }[support.color] || '?') + '援');
  $('#badges').replaceChildren(...badges.map(b => el('span', '', b)));
  $('#stats').replaceChildren();
  if (data.tags) {
    for (const key of ['atk', 'armor', 'health']) {
      const stat = el('span', key);
      stat.innerHTML = icon(key);
      stat.append(String(data.tags[key] ?? (key === 'armor' ? 0 : '–')));
      $('#stats').append(stat);
    }
  } else $('#stats').innerHTML = icon('flash');
  const row = $('#list [aria-current]');
  if (row) {
    row.querySelector('b').textContent = draft.data.name.zh || '未命名';
    if (data.collectible) row.querySelector('.price').textContent = draft.data.cost ?? '–';
  }
}

function message(text = '') {
  $('#error').textContent = text;
  $('#error').hidden = !text;
  if (text) $('#error').scrollIntoView({ block: 'nearest' });
}

function refresh() {
  const dirty = changed();
  $('#save').disabled = saving || !dirty || invalidScript;
  $('#reset').disabled = saving || !dirty;
  $('#status').textContent = saving ? '正在校验…' : dirty ? '未保存' : '已保存';
  $('#status').classList.toggle('dirty', dirty);
  $('#compare').hidden = !dirty;
  if (!dirty) compare(false);
  preview();
}

function compare(on) {
  $('#compare').setAttribute('aria-pressed', String(on));
  $('#compare').textContent = on ? '返回修改稿' : '对比原卡';
}

function update() {
  compare(false);
  message();
  refresh();
}

// Bind each control directly to the current draft. The saved snapshot stays immutable.
function field(label, control, symbol) {
  const box = el('div', 'field'), caption = el('span', 'caption-label');
  if (symbol) caption.innerHTML = icon(symbol);
  caption.append(label);
  box.append(caption, control);
  const input = control.querySelector('input') || control;
  input.setAttribute('aria-label', label);
  caption.onclick = () => input.focus();
  return box;
}

function textField(label, obj, key) {
  const input = el('input');
  input.value = obj[key] ?? '';
  input.required = true;
  input.oninput = () => { obj[key] = input.value; update(); };
  return field(label, input);
}

function options(label, obj, key, choices) {
  const select = el('select');
  for (const [value, name] of Object.entries(choices)) select.add(new Option(name, value));
  select.value = obj[key];
  select.onchange = () => { obj[key] = select.value; update(); };
  return field(label, select);
}

function number(label, obj, key, min, symbol, max) {
  const box = el('div', 'stepper');
  const input = el('input');
  input.type = 'number';
  input.required = true;
  if (min != null) input.min = min;
  if (max != null) input.max = max;
  input.value = obj[key] === null ? '' : obj[key] ?? 0;
  input.oninput = () => {
    const value = Number.isNaN(input.valueAsNumber) ? null : input.valueAsNumber;
    if (value === 0 && obj === draft.data.tags && !(key in original().data.tags))
      delete obj[key];
    else obj[key] = value;
    update();
  };
  function step(delta) {
    const button = el('button', '', delta > 0 ? '+' : '−');
    button.setAttribute('aria-label', (delta > 0 ? '增加' : '减少') + label);
    button.onclick = () => {
      if (delta > 0) input.stepUp(); else input.stepDown();
      input.oninput();
    };
    return button;
  }
  box.append(step(-1), input, step(1));
  return field(label, box, symbol);
}

function toggle(title, checked, apply) {
  const label = el('label', 'toggle'), input = el('input');
  input.type = 'checkbox';
  input.checked = checked;
  input.onchange = () => { apply(input.checked); update(); };
  label.append(input, title);
  return label;
}

function row(...fields) {
  const group = el('div', 'row');
  group.append(...fields);
  return group;
}

function heroFields(panel, data, script) {
  const names = test => Object.fromEntries(sorted.filter(test).map(c => [c.id, c.data.name.zh]));
  panel.append(el('h3', '', '英雄搭配'),
    row(textField('主题', data, 'theme'), options('招牌卡', data, 'signature', names(c => c.data.hero === draft.id))),
    options('联动英雄', data, 'partner', names(c => c.data.kind === 'hero' && c.id !== draft.id)),
    textField('搭配说明', data, 'combo'));
  for (const [key, title] of [['passive', '被动'], ['active', '主动']]) {
    const skill = script[key];
    if (!skill || typeof skill !== 'object') continue;
    panel.append(el('h3', '', title + '技能'), textField(title + '技能名称', skill, 'name'),
      textField(title + '技能说明', skill, 'text'));
    if (key === 'active') panel.append(row(number('技能费用', skill, 'cost', 1, 'cost', 10),
      number('冷却轮数', skill, 'cooldown', 1)), toggle('技能迅捷', !!skill.quick,
      on => { if (on) skill.quick = true; else delete skill.quick; }));
  }
}

function effectFields(panel) {
  const names = { 'act.hit': '伤害', 'act.draw': '抽牌数量', 'act.restore_crystals': '回复光晶',
    'act.shift': '位移格数', 'act.heal': '治疗量', 'act.summon': '召唤数量', 'act.refresh_skill': '冷却缩减' };
  const fields = [];
  function visit(obj, path) {
    if (!obj || typeof obj !== 'object') return;
    for (const [key, value] of Object.entries(obj)) {
      const next = path + (Array.isArray(obj) ? '[' + key + ']' : '.' + key);
      if (typeof value === 'number' && ['count', 'amount', 'delta'].includes(key) && names[obj.op]) {
        const item = number(names[obj.op], obj, key, key === 'delta' ? null : 1);
        item.append(el('code', '', next));
        fields.push(item);
      } else if (typeof value === 'object') visit(value, next);
    }
  }
  visit(draft.script, 'script');
  if (fields.length) {
    const section = el('div', 'effects');
    section.append(...fields);
    panel.append(el('h3', '', '效果数值'), section);
  }
}

function properties() {
  const { data, script } = draft;
  const panel = $('#properties');
  panel.replaceChildren(el('h3', '', '基础信息'),
    row(textField('中文名', data.name, 'zh'), textField('英文名', data.name, 'en')),
    row(options('稀有度', data, 'rarity', rarities), options('所属卡集', draft, 'set', sets)));
  const values = [];
  if (data.collectible) values.push(number('费用', data, 'cost', 0, 'cost'));
  if (data.tags) {
    values.push(number('攻击', data.tags, 'atk', 0, 'atk'), number('护甲', data.tags, 'armor', 0, 'armor'),
      number('生命', data.tags, 'health', 1, 'health'));
  }
  panel.append(el('h3', '', '战斗属性'), row(...values));
  const toggles = el('div', 'toggles');
  if (data.collectible)
    toggles.append(toggle('迅捷', !!data.quick, on => { if (on) data.quick = true; else delete data.quick; }));
  if (data.kind === 'minion') {
    for (const [key, label] of [['taunt', '入场嘲讽'], ['feeble', '羸弱']]) {
      toggles.append(toggle(label, data.flags?.includes(key), on => {
        const flags = new Set(data.flags);
        if (on) flags.add(key); else flags.delete(key);
        if (flags.size) data.flags = [...flags]; else delete data.flags;
      }));
    }
  }
  if (data.tags) {
    const direction = el('select');
    direction.setAttribute('aria-label', '攻击方向');
    direction.title = '斜攻只能指向相邻敌军。该侧无人或目标离开时改攻正面。';
    for (const [label, value] of [['正面', 0], ['左斜攻', -1], ['右斜攻', 1]])
      direction.add(new Option(label, value));
    direction.value = data.tags.direction ?? 0;
    direction.onchange = () => {
      if (direction.value === '0' && !('direction' in original().data.tags)) delete data.tags.direction;
      else data.tags.direction = Number(direction.value);
      update();
    };
    toggles.append(direction);
  }
  if (toggles.childElementCount) panel.append(toggles);

  const heading = el('h3', '', '卡面文案'), count = el('span', '', description.length + ' / 18');
  const input = el('textarea');
  input.setAttribute('aria-label', '卡面文案');
  input.rows = 2;
  input.required = true;
  input.value = description;
  function checkDescription() {
    count.textContent = description.length + ' / 18';
    const invalid = description.length > 18 || /[\r\n]/.test(description);
    count.classList.toggle('warn', invalid);
    input.setCustomValidity(invalid ? '文案限单行 18 字。' : '');
  }
  checkDescription();
  input.oninput = () => {
    description = input.value;
    checkDescription();
    update();
  };
  heading.append(count);
  panel.append(heading, input, el('p', 'hint', '文案仅用于展示，实际效果由脚本决定。'));
  if (data.kind === 'hero') heroFields(panel, data, script);
  effectFields(panel);
}

function scriptInfo() {
  let script;
  try {
    script = JSON.parse($('#code').value);
    if (!script || Array.isArray(script) || typeof script !== 'object') throw Error('脚本应为 JSON 对象。');
    draft.script = script;
    invalidScript = false;
    $('#syntax').textContent = 'JSON 格式正确，保存时将校验规则。';
  } catch (error) {
    invalidScript = true;
    $('#syntax').textContent = error.message;
  }
  $('#syntax').classList.toggle('warn', invalidScript);
  const refs = $('#references');
  refs.replaceChildren();
  if (invalidScript) return;
  for (const [id, enchantment] of Object.entries(snapshot.bundle.enchantments)) {
    if (!$('#code').value.includes('"' + id + '"')) continue;
    if (!refs.childElementCount) refs.append(el('h3', '', '引用的附魔（只读）'));
    refs.append(el('pre', '', pretty(enchantment)));
  }
}

function panel(name) {
  if (name === 'properties' && invalidScript) return $('#code').focus();
  if (name === 'script' && $('#script').hidden) {
    $('#code').value = pretty(draft.script);
    scriptInfo();
  }
  if (name === 'properties' && !$('#properties').hidden) return;
  if (name === 'properties') properties();
  $('#properties').hidden = name !== 'properties';
  $('#script').hidden = name !== 'script';
  for (const tab of document.querySelectorAll('#tabs button'))
    tab.setAttribute('aria-pressed', String(tab.dataset.panel === name));
}

function select(id) {
  const sameCard = draft?.id === id;
  if (!sameCard && changed()) filter();
  draft = structuredClone(cards[id]);
  description = snapshot.descriptions[id];
  invalidScript = false;
  $('#cardId').textContent = id;
  $('#preview').dataset.color = draft.data.colors[0];
  $('#glow').replaceChildren(painting(id, { preview: true }));
  $('#painting').replaceChildren(painting(id, { preview: true }));
  $('#card').hidden = false;
  const owner = $('#owner'), hero = cards[draft.data.hero];
  owner.replaceChildren();
  if (hero) {
    const portrait = el('span', 'thumb');
    portrait.append(painting(hero.id));
    owner.append(portrait, hero.data.name.zh, el('i'));
  }
  owner.append(colors[draft.data.colors[0]]);
  const scroll = sameCard ? $('#properties').scrollTop : 0;
  properties();
  $('#properties').scrollTop = scroll;
  if (!$('#script').hidden) {
    $('#code').value = pretty(draft.script);
    scriptInfo();
  }
  history.replaceState(null, '', '#' + id);
  markSelection(true);
  update();
}

async function request(path, options) {
  const res = await fetch(path, options);
  const body = await res.json();
  if (!res.ok) throw Error(body.error || '无法读取卡表。');
  return body;
}

async function save() {
  if (!changed() || saving || invalidScript) return false;
  if ($('#properties :invalid')) {
    panel('properties');
    const invalid = $('#properties :invalid');
    if (invalid) { invalid.reportValidity(); return false; }
  }
  saving = true;
  message();
  refresh();
  $('main').inert = true;
  try {
    const result = await request('/api/cards/' + draft.id, {
      method: 'PUT', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ revision: snapshot.revision, card: draft, description }),
    });
    catalog(result);
    select(draft.id);
    return true;
  } catch (error) {
    message(error.message);
    return false;
  } finally {
    $('main').inert = false;
    saving = false;
    refresh();
  }
}

function choose(id, reset = false) {
  if (!draft || saving || !id) return;
  document.body.classList.remove('browsing');
  if (draft.id === id && !reset) return;
  if (!changed()) return select(id);
  const dialog = $('#confirm');
  $('#confirm p').textContent = reset ? '放弃对当前卡牌的修改，恢复到上次保存的版本？' :
    '切换到「' + cards[id].data.name.zh + '」前，是否保存对「' + original().data.name.zh + '」的修改？';
  $('#confirm [value=save]').hidden = reset || invalidScript;
  dialog.returnValue = 'cancel';
  dialog.onclose = async () => {
    if (dialog.returnValue === 'discard' || (dialog.returnValue === 'save' && await save())) select(id);
  };
  dialog.showModal();
}

function move(delta) {
  const index = visible.indexOf(draft?.id);
  if (visible.length) choose(visible[index < 0 ? (delta < 0 ? visible.length - 1 : 0) :
    (index + delta + visible.length) % visible.length]);
}

$('#menu').onclick = () => {
  document.body.classList.add('browsing');
  markSelection(true);
};
$('#scrim').onclick = $('#close').onclick = () => document.body.classList.remove('browsing');
$('#list').onclick = event => choose(event.target.closest('[data-id]')?.dataset.id);
$('#query').oninput = $('#type').onchange = $('#hero').onchange = () => {
  filter();
  $('#list').scrollTop = 0;
  if (!draft) return;
  if (visible.length && !visible.includes(draft.id) && !changed()) select(visible[0]);
  else preview();
};
$('#colors').onclick = event => {
  const button = event.target.closest('button');
  if (!button || !cards) return;
  color = button.dataset.color;
  for (const other of $('#colors').children) other.setAttribute('aria-pressed', String(button === other));
  heroOptions();
  $('#query').oninput();
};
$('#clear').onclick = () => {
  $('#query').value = $('#type').value = $('#hero').value = '';
  $('#colors button').click();
};
$('#tabs').onclick = event => {
  const name = event.target.closest('button')?.dataset.panel;
  if (draft && name) panel(name);
};
$('#code').oninput = () => { scriptInfo(); update(); };
$('#format').onclick = () => {
  if (!invalidScript) $('#code').value = pretty(draft.script);
  $('#code').focus();
};
$('#compare').onclick = () => {
  compare($('#compare').getAttribute('aria-pressed') !== 'true');
  preview();
};
$('#art').onclick = () => {
  const full = $('#preview').classList.toggle('full');
  $('#art').setAttribute('aria-pressed', String(full));
  $('#art span').textContent = full ? '返回卡面' : '查看原画';
};
$('#prev').onclick = () => move(-1);
$('#next').onclick = () => move(1);
$('#reset').onclick = () => choose(draft.id, true);
$('#save').onclick = save;
window.addEventListener('beforeunload', event => {
  if (changed()) { event.preventDefault(); event.returnValue = true; }
});
document.addEventListener('keydown', event => {
  if (event.isComposing || $('#confirm').open || saving || !draft) return;
  if (event.metaKey || event.ctrlKey) {
    if (event.key.toLowerCase() === 's') { event.preventDefault(); save(); }
    return;
  }
  if (event.key === 'Escape') $('#close').click();
  if (event.target.matches('input, textarea, select')) return;
  if (event.key === '/') {
    event.preventDefault();
    if ($('#menu').offsetWidth) $('#menu').click();
    $('#query').focus();
  }
  if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') move(event.key === 'ArrowLeft' ? -1 : 1);
});

if (!navigator.platform.includes('Mac')) $('#save kbd').textContent = 'Ctrl S';
try {
  catalog(await request('/api/cards'));
  const hash = location.hash.slice(1);
  select(Object.hasOwn(cards, hash) ? hash : cards.PF1_R05 ? 'PF1_R05' : sorted[0].id);
} catch (error) {
  $('#status').textContent = '载入失败';
  message('请用 scripts/dev-card.sh 启动编辑器。' + error.message);
}
