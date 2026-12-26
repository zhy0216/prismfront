import { changes, display } from './changes.mjs';
import { exportFile, statusLabel } from './export.mjs';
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
export const filterStatus = () => $('#suggestionFilter').hidden ? '' :
  $('#suggestionFilter [aria-pressed=true]').dataset.status;

function showSuggestions(show) {
  $('#suggestedOnly').setAttribute('aria-pressed', String(show));
  $('#suggestionFilter').hidden = !show;
  for (const button of $('#suggestionFilter').children)
    button.setAttribute('aria-pressed', String(button.dataset.status === 'all'));
}

export function savedMark(item) {
  const mark = ui.el('span', 'saved-mark');
  mark.dataset.status = item.status;
  mark.title = '建议' + statusLabel(item.status);
  mark.setAttribute('aria-label', mark.title);
  return mark;
}

export function setup(editor) {
  ui = editor;
  $('header').append($('#adminTools'));
  $('#query').placeholder = '搜索卡名、效果、建议或 ID';
  $('.filters h2').insertBefore($('#suggestedOnly'), $('#close'));
  $('.filters h2').after($('#suggestionFilter'));
  $('#editor').append($('#suggestionEditor'));
  note.oninput = ui.update;
  $('#suggestedOnly').onclick = () => {
    showSuggestions(!filterStatus());
    ui.filter();
  };
  const filters = $('#suggestionFilter');
  for (const button of filters.children) button.onclick = () => {
    for (const item of filters.children) item.setAttribute('aria-pressed', String(item === button));
    ui.filter();
  };
  $('#clear').addEventListener('click', () => showSuggestions(false), true);
  $('#diffButton').onclick = () => showDiff('改动详情', fields);
  $('#deleteSuggestion').onclick = confirmDelete;
  $('#toggleDone').onclick = () => ui.save('status');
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
  const done = [...entries.values()].filter(item => item.status === 'done').length;
  $('#suggestedOnly b').textContent = entries.size;
  $('#suggestionFilter [data-status=done] b').textContent = done;
  $('#export b').textContent = $('#suggestionFilter [data-status=pending] b').textContent = entries.size - done;
  $('#export').title = '待处理 ' + (entries.size - done) + ' 条，已完成 ' + done + ' 条';
  if (!entries.size) showSuggestions(false);
}

export function select(id, card, description) {
  const entry = saved(id);
  note.value = entry?.note ?? '';
  const status = $('#reviewStatus');
  status.hidden = $('#toggleDone').hidden = $('#deleteSuggestion').hidden = !entry;
  if (entry) {
    status.dataset.status = entry.status;
    status.textContent = statusLabel(entry.status);
    $('#toggleDone').textContent = entry.status === 'done' ? '重新打开' : '标为已完成';
  }
  const updates = entry ? changes(entry.original, { card, description }) : [];
  $('#outdated').hidden = !updates.length;
  $('#catalogDiff').onclick = () => showDiff('提交时的原卡 → 当前卡表', updates);
  $('#resolveConflict').hidden = true;
  $('#noteHint').hidden = false;
  $('#noteHint').title = entry ? '基于 ' + entry.bundleId + ' · ' + entry.updatedAt : '';
}

export function refresh(original, proposed, busy, invalid, dirty) {
  fields = changes(original, proposed);
  const entry = saved(original.card.id);
  $('#toggleDone').disabled = busy || dirty;
  $('#toggleDone').title = dirty ? '请先保存或重置草稿' : '';
  $('#noteHint').textContent = !entry ? '仅保存建议，不会修改游戏卡表' :
    dirty && entry.status === 'done' ? '重新保存后转为待处理' : '上次保存 · ' + time(entry);
  $('#export').disabled = $('#logout').disabled = busy;
  $('#diffButton').disabled = invalid || !fields.length;
  $('#diffButton').textContent = invalid ? '脚本格式有误' : fields.length ? '查看 ' + fields.length + ' 项改动' : '暂无改动';
  $('#noteCount').hidden = note.value.length < 1800;
  $('#noteCount').textContent = note.value.length + ' / 2000';
  return fields.length > 0;
}

export async function persist(body, operation) {
  const id = body.card.id;
  const version = saved(id)?.version ?? null;
  const path = 'suggestions/' + id;
  try {
    if (operation === 'delete') {
      await request(path, 'DELETE', { version });
      entries.delete(id);
    } else if (operation === 'status') {
      const status = saved(id).status === 'done' ? 'pending' : 'done';
      entries.set(id, await request(path, 'PATCH', { status, version }));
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
      latest ? report('最新建议 · ' + statusLabel(latest.status) + ' · ' + time(latest), latest.note, changes(latest.original, latest.proposed)) :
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
  dialog.onclose = () => { if (dialog.returnValue === 'remove') ui.save('delete'); };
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

function showDiff(title, changes) {
  $('#diffTitle').textContent = title + ' · ' + ui.current();
  $('#diffContent').replaceChildren(diffRows(changes));
  $('#diffDialog').showModal();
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
  checkbox.checked = item.status !== 'done';
  const thumb = ui.el('span', 'thumb');
  if (ui.hasCard(cardId)) thumb.append(ui.painting(cardId, { lazy: true }));
  const title = ui.el('span', 'label');
  title.append(ui.el('b', '', name), ui.el('small', '', cardId));
  label.append(checkbox, thumb, title);
  const status = ui.el('span', 'review-status', statusLabel(item.status));
  status.dataset.status = item.status;
  heading.append(label, status, ui.el('time', '', time(item)));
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
