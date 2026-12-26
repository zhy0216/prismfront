import { changes, display } from './changes.mjs';

const factions = { red: '红', green: '绿', blue: '蓝' };
const kinds = { hero: '英雄', minion: '小兵', spell: '法术' };
export const statusLabel = status => status === 'done' ? '已完成' : '待处理';

function info({ original }) {
  const { data } = original.card;
  return [data.name.zh, factions[data.colors[0]], data.kind === 'minion' && !data.collectible ? '衍生小兵' : kinds[data.kind]];
}

// Treat free text as data even when pasted into Markdown or opened in a spreadsheet.
function markdown(value) {
  return String(value).replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;')
    .replace(/([\\`*_[\]|~!#])/g, '\\$1').replace(/\r?\n|\r/g, '<br>');
}

function csv(value) {
  let text = String(value);
  if (/^[\s\u0000-\u001f]*[+=@－＋＝＠-]/u.test(text) || /^[\t\r\n]/.test(text)) text = "'" + text;
  return '"' + text.replaceAll('"', '""') + '"';
}

function markdownFile(items, time) {
  const lines = ['# 棱镜前线 · 卡牌修改建议', '', '共 ' + items.length + ' 张卡牌 · 导出时间 ' + time, ''];
  for (const item of items) {
    const [name, color, kind] = info(item);
    lines.push('## ' + markdown(name) + ' · `' + item.cardId + '`', '',
      color + '色 · ' + kind + ' · ' + statusLabel(item.status) + ' · 基于 `' + item.bundleId + '` · 更新于 ' + item.updatedAt, '');
    if (item.note) lines.push('**建议说明**　' + markdown(item.note), '');
    if (item.changes.length) {
      lines.push('| 修改项 | 原卡 | 建议 |', '| --- | --- | --- |');
      for (const { path, label, before, after } of item.changes)
        lines.push('| ' + [label, display(path, before), display(path, after)].map(markdown).join(' | ') + ' |');
      lines.push('');
    }
  }
  return lines.join('\n');
}

function csvFile(items) {
  const rows = [['卡牌 ID', '卡名', '颜色', '类型', '修改项', '字段路径', '原卡', '建议值', '建议说明', '卡表版本', '更新时间 (UTC)', '建议状态']];
  for (const item of items) {
    const fields = item.changes.length ? item.changes : [{ label: '仅说明', path: '' }];
    for (const { path, label, before, after } of fields) {
      rows.push([item.cardId, ...info(item), label, path, path && display(path, before), path && display(path, after),
        item.note, item.bundleId, item.updatedAt, statusLabel(item.status)]);
    }
  }
  return '\uFEFF' + rows.map(row => row.map(csv).join(',')).join('\r\n') + '\r\n';
}

export function exportFile(suggestions, format, time = new Date().toISOString()) {
  const items = suggestions.map(({ cardId, bundleId, original, proposed, note, updatedAt, status }) => ({
    cardId, bundleId, updatedAt, status, note, changes: changes(original, proposed), original, proposed,
  }));
  const filename = '棱镜前线-卡牌建议-' + time.slice(0, 10) + '.' + format;
  if (format === 'md') return { filename, mime: 'text/markdown', text: markdownFile(items, time) };
  if (format === 'csv') return { filename, mime: 'text/csv', text: csvFile(items) };
  if (format !== 'json') throw Error('未知的导出格式。');
  const content = { schema: 'prismfront-card-suggestions/v1', exportedAt: time, suggestions: items };
  return { filename, mime: 'application/json', text: JSON.stringify(content, null, 2) + '\n' };
}
