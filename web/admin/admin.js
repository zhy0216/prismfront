import { changes, display } from './changes.mjs';
import { exportFile } from './export.mjs';
import { bindLogin, request as api } from './login.js';

const $ = selector => document.querySelector(selector);
const datetime = new Intl.DateTimeFormat('zh-CN', {
  month: 'numeric', day: 'numeric', hour: '2-digit', minute: '2-digit', hourCycle: 'h23',
});
const time = item => datetime.format(new Date(item.updatedAt));
const note = $('#note');
const entries = new Map();
let ui, fields = [], exporting = [], renewing;

export const saved = id => entries.get(id);
export const noteChanged = id => note.value !== (saved(id)?.note ?? '');
export const onlySuggested = () => $('#suggestedOnly').getAttribute('aria-pressed') === 'true';

export function setup(editor) {
  ui = editor;
  $('header').append($('#adminTools'));
  $('#query').placeholder = '搜索卡名、效果、建议或 ID';
  $('.filters h2').insertBefore($('#suggestedOnly'), $('#close'));
  $('#editor').append($('#suggestionEditor'));
  note.oninput = ui.update;
  $('#suggestedOnly').onclick = () => {
    $('#suggestedOnly').setAttribute('aria-pressed', String(!onlySuggested()));
    ui.filter();
  };
  $('#clear').addEventListener('click', () => $('#suggestedOnly').setAttribute('aria-pressed', 'false'), true);
  $('#diffButton').onclick = () => {
    $('#diffTitle').textContent = '改动详情 · ' + ui.current();
    $('#diffContent').replaceChildren(diffRows(fields));
    $('#diffDialog').showModal();
  };
  $('#deleteSuggestion').onclick = confirmDelete;
  $('#resolveConflict').onclick = checkLatest;
  $('#export').onclick = openExport;
  $('#saveFirst').onclick = async () => {
    $('#exportDialog').close();
    if (await ui.save()) openExport();
  };
  $('#checkAll').onchange = () => {
    for (const checkbox of document.querySelectorAll('#suggestions input')) checkbox.checked = $('#checkAll').checked;
    countSelection();
  };
  $('#suggestions').onchange = countSelection;
  $('#download').onclick = download;
  for (const button of document.querySelectorAll('[data-close]')) button.onclick = () => button.closest('dialog').close();
  $('#logout').onclick = logout;
  bindLogin(() => $('#renew').close('ok'));
  window.addEventListener('pageshow', event => { if (event.persisted) location.reload(); });
}

// Retry only after explicit reauthentication, without navigating away from an unsaved card.
export async function request(...args) {
  try {
    return await api(...args);
  } catch (error) {
    if (error.status !== 401) throw error;
    if (!renewing) {
      const dialog = $('#renew');
      dialog.returnValue = '';
      $('#loginError').textContent = '';
      renewing = new Promise(resolve => {
        dialog.onclose = () => {
          renewing = null;
          $('#password').value = '';
          resolve(dialog.returnValue === 'ok');
        };
      });
      dialog.showModal();
      $('#password').focus();
    }
    if (await renewing) return api(...args);
    throw Error('登录已过期。请重新登录后继续。');
  }
}

export function setSuggestions(list) {
  entries.clear();
  for (const entry of list) entries.set(entry.cardId, entry);
  counts();
}

function counts() {
  $('#export b').textContent = $('#suggestedOnly b').textContent = entries.size;
  if (!entries.size) $('#suggestedOnly').setAttribute('aria-pressed', 'false');
}

export function select(id, card, description) {
  const entry = saved(id);
  note.value = entry?.note ?? '';
  $('#deleteSuggestion').hidden = !entry;
  $('#outdated').hidden = !entry || !changes(entry.original, { card, description }).length;
  $('#resolveConflict').hidden = true;
  $('#noteHint').hidden = false;
  $('#noteHint').textContent = entry ? '上次保存 · ' + time(entry) : '仅保存建议，不会修改游戏卡表';
  $('#noteHint').title = entry ? '基于 ' + entry.bundleId + ' · ' + entry.updatedAt : '';
}

export function refresh(original, proposed, busy, invalid) {
  fields = changes(original, proposed);
  $('#export').disabled = $('#logout').disabled = busy;
  $('#diffButton').disabled = invalid || !fields.length;
  $('#diffButton').textContent = invalid ? '脚本格式有误' : fields.length ? '查看 ' + fields.length + ' 项改动' : '暂无改动';
  $('#noteCount').hidden = note.value.length < 1800;
  $('#noteCount').textContent = note.value.length + ' / 2000';
  return fields.length > 0;
}

export async function persist(body, remove) {
  const id = body.card.id;
  const version = saved(id)?.version ?? null;
  const path = 'suggestions/' + id;
  try {
    if (remove) {
      await request(path, 'DELETE', { version });
      entries.delete(id);
    } else {
      const entry = await request(path, 'PUT', { ...body, note: note.value, version });
      entries.set(id, entry);
    }
    counts();
  } catch (error) {
    if (error.status === 409) {
      $('#resolveConflict').hidden = false;
      $('#noteHint').hidden = true;
    }
    throw error;
  }
}

async function checkLatest() {
  const dialog = $('#conflict');
  const load = $('#conflict [value=load]');
  const versions = $('#versions');
  const id = ui.current();
  const report = (title, text, diff) => {
    const section = ui.el('section');
    section.append(ui.el('h3', '', title));
    if (text) section.append(ui.el('p', '', text));
    if (diff.length) section.append(diffRows(diff));
    return section;
  };
  dialog.returnValue = 'cancel';
  load.disabled = true;
  $('#resolveConflict').disabled = true;
  versions.replaceChildren(ui.el('p', '', '读取中…'));
  dialog.showModal();
  try {
    const data = await request('cards');
    if (!dialog.open) return;
    const latest = data.suggestions.find(item => item.cardId === id);
    versions.replaceChildren(
      latest ? report('最新建议 · ' + time(latest), latest.note, changes(latest.original, latest.proposed)) :
        report('最新版本', '当前没有这张卡的已保存建议。', []),
      report('当前草稿', note.value, fields));
    dialog.onclose = () => {
      if (dialog.returnValue === 'load') ui.reload(data);
    };
    load.disabled = false;
  } catch (error) {
    versions.replaceChildren(ui.el('p', 'warn', error.message));
  } finally {
    $('#resolveConflict').disabled = false;
  }
}

function confirmDelete() {
  const dialog = $('#remove');
  const entry = saved(ui.current());
  $('#removeTitle').textContent = '删除「' + entry.original.card.data.name.zh + '」的建议？';
  $('#remove p').textContent = '这条建议将从共享清单中删除，原卡会保留。' +
    (ui.changed() ? '当前未保存的修改也会丢失。' : '');
  dialog.returnValue = 'cancel';
  dialog.onclose = () => { if (dialog.returnValue === 'remove') ui.save(true); };
  dialog.showModal();
}

async function logout() {
  if (ui.changed()) {
    const dialog = $('#leave');
    dialog.returnValue = 'cancel';
    dialog.showModal();
    await new Promise(resolve => { dialog.onclose = resolve; });
    if (dialog.returnValue !== 'exit') return;
  }
  $('main').inert = $('header').inert = true;
  try {
    await api('logout', 'POST', {});
    if (ui.current()) ui.reload();
    location.replace('/admin');
  } catch (error) {
    $('main').inert = $('header').inert = false;
    ui.message('退出失败，请重试。' + error.message);
  }
}

function diffRows(changes) {
  const box = ui.el('div', 'diff-rows');
  for (const { label, path, before, after } of changes) {
    const row = ui.el('div', 'diff-row');
    const title = ui.el('b', '', label);
    title.title = path;
    const values = ui.el('div', 'values');
    values.append(ui.el('del', '', display(path, before)), ui.el('span', '', '→'), ui.el('ins', '', display(path, after)));
    row.append(title, values);
    box.append(row);
  }
  return box;
}

async function openExport() {
  const dialog = $('#exportDialog');
  const list = $('#suggestions');
  exporting = [];
  $('#unsaved').hidden = !ui.changed();
  $('#saveFirst').disabled = $('#save').disabled;
  list.replaceChildren(ui.el('p', 'no-entries', '正在读取最新建议…'));
  countSelection();
  dialog.showModal();
  try {
    const { suggestions } = await request('suggestions');
    if (!dialog.open) return;
    exporting = suggestions;
    // Opening the list refreshes edits made by other sessions. Do not replace
    // the version a dirty draft started with, even when the list is newer.
    if (!ui.changed() && (entries.size !== suggestions.length ||
        suggestions.some(item => saved(item.cardId)?.version !== item.version))) {
      setSuggestions(suggestions);
      ui.reload();
    }
    if (suggestions.length) list.replaceChildren(...suggestions.map(reviewRow));
    else list.replaceChildren(ui.el('p', 'no-entries', '还没有已保存的建议。选一张卡牌，修改属性或填写建议说明后保存。'));
    countSelection();
  } catch (error) {
    list.replaceChildren(ui.el('p', 'no-entries warn', '读取建议失败。' + error.message));
  }
}

function reviewRow(item, index) {
  const { cardId, original, proposed } = item;
  const name = original.card.data.name.zh;
  const row = ui.el('article', 'review-row');
  const heading = ui.el('div', 'review-heading');
  const label = ui.el('label');
  const checkbox = ui.el('input');
  checkbox.type = 'checkbox';
  checkbox.value = index;
  checkbox.checked = true;
  const thumb = ui.el('span', 'thumb');
  if (ui.hasCard(cardId)) thumb.append(ui.painting(cardId, { lazy: true }));
  const title = ui.el('span', 'label');
  title.append(ui.el('b', '', name), ui.el('small', '', cardId));
  label.append(checkbox, thumb, title);
  heading.append(label, ui.el('time', '', time(item)));
  if (ui.hasCard(cardId)) {
    const edit = ui.el('button', '', '编辑');
    edit.onclick = () => {
      $('#exportDialog').close();
      ui.choose(cardId);
    };
    heading.append(edit);
  }
  row.append(heading);
  if (item.note) row.append(ui.el('p', 'review-note', item.note));
  const diff = changes(original, proposed);
  if (diff.length) row.append(diffRows(diff));
  return row;
}

function selected() {
  return [...document.querySelectorAll('#suggestions input:checked')].map(box => exporting[box.value]);
}

function countSelection() {
  const count = selected().length;
  const all = $('#checkAll');
  all.disabled = !exporting.length;
  all.checked = count > 0 && count === exporting.length;
  all.indeterminate = count > 0 && count !== exporting.length;
  $('#download').disabled = !count;
  $('#selectedCount').textContent = '已选 ' + count + ' / ' + exporting.length + ' 张';
}

function download() {
  const file = exportFile(selected(), $('#exportFormat').value);
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([file.text], { type: file.mime + ';charset=utf-8' }));
  link.download = file.filename;
  document.body.append(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(link.href), 30000);
}
