import { execFile } from 'node:child_process';
import { createHash } from 'node:crypto';
import { copyFileSync, mkdtempSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { promisify } from 'node:util';

const project = resolve(import.meta.dirname, '../..');
const run = promisify(execFile);
const format = value => JSON.stringify(value, null, 2) + '\n';
const isObject = value => value !== null && typeof value === 'object' && !Array.isArray(value);
const failure = (statusCode, message) => Object.assign(new Error(message), { statusCode });
const conflict = () => failure(409, '卡表、文案或预构筑已在别处修改。请刷新后重新编辑。');

function readSource(dir) {
  const cards = readFileSync(join(dir, 'cards.json'), 'utf8');
  const descriptions = readFileSync(join(dir, 'descriptions.json'), 'utf8');
  const presets = readFileSync(join(dir, 'presets.json'), 'utf8');
  const revision = createHash('sha256').update(cards).update('\0').update(descriptions)
    .update('\0').update(presets).digest('hex');
  return { cards, descriptions, revision };
}

export function loadCards({ dataDir = join(project, 'data') } = {}) {
  const { cards, descriptions, revision } = readSource(dataDir);
  return { revision, bundle: JSON.parse(cards), descriptions: JSON.parse(descriptions) };
}

// Follow docs/卡表.md. Use the game's operation list and fingerprint, including
// System.Text.Json's escaping rules. Only accept an explicit successful final run.
async function validate(bundle, dir, staging) {
  const cards = join(staging, 'cards.json');
  const args = ['--headless', '--path', project, '--log-file', join(staging, 'godot.log'),
    '--', 'ir-validate', cards, join(dir, 'presets.json'), join(staging, 'descriptions.json')];
  for (let attempt = 0; attempt < 3; attempt++) {
    writeFileSync(cards, format(bundle));
    try {
      const { stdout } = await run(process.env.GODOT_BIN || 'godot', args, { timeout: 15000 });
      if (stdout.includes('卡表校验通过 · ' + bundle.bundleId)) return;
      break;
    } catch (error) {
      const reason = error.stderr?.match(/^ERROR: System\.[\w.]+Exception: (.+)$/m)?.[1];
      if (!reason) throw failure(503, '无法运行卡表校验，请检查 Godot .NET 并重新启动编辑器。');
      const ops = reason.match(/^\$ · opsUsed 应为 (\[.*\])$/);
      const id = reason.match(/^\$ · bundleId 应为 (pf1@[a-f0-9]{16})$/);
      if (ops) bundle.opsUsed = JSON.parse(ops[1]);
      else if (id) bundle.bundleId = id[1];
      else throw failure(422, reason.slice(0, 240));
    }
  }
  throw failure(503, '卡表校验未完成，文件未保存。');
}

function publish(dir, staging, revision) {
  // Synchronous compare and replace so concurrent requests cannot interleave
  // after validation. Stage beside the originals for same-filesystem renames.
  const current = readSource(dir);
  if (current.revision !== revision) throw conflict();
  const cards = join(dir, 'cards.json');
  const stagedCards = join(staging, 'cards.json');
  const stagedText = join(staging, 'descriptions.json');
  const updateCards = current.cards !== readFileSync(stagedCards, 'utf8');
  const updateText = current.descriptions !== readFileSync(stagedText, 'utf8');
  const backup = join(staging, 'previous.json');
  if (updateCards && updateText) copyFileSync(cards, backup);
  if (updateCards) renameSync(stagedCards, cards);
  try {
    if (updateText) renameSync(stagedText, join(dir, 'descriptions.json'));
  } catch (error) {
    if (updateCards) renameSync(backup, cards);
    throw error;
  }
}

export async function saveCard(id, input, { dataDir = join(project, 'data') } = {}) {
  const dir = resolve(dataDir);
  const { bundle, descriptions, revision } = loadCards({ dataDir: dir });
  const { card, description } = input ?? {};
  if (!Object.hasOwn(bundle.cards, id)) throw failure(404, '找不到该卡牌。');
  if (input?.revision !== revision) throw conflict();
  if (card?.id !== id || !isObject(card.data) || !isObject(card.script))
    throw failure(422, '请提交同一 ID 的完整卡牌。');
  if (Object.hasOwn(card.data, 'text') && !isObject(card.data.text))
    throw failure(422, 'data.text 应为对象。');
  if (typeof description !== 'string' || !description.trim() || /[\r\n]/.test(description) || description.length > 18)
    throw failure(422, '卡面文案须为 1 至 18 个字符，不能换行。');

  // Legacy cards with no inline text use descriptions.json alone.
  const data = { ...card.data };
  const text = data.text ?? bundle.cards[id].data.text;
  if (text) data.text = { ...text, zh: description };
  bundle.cards[id] = { ...card, data };
  descriptions[id] = description;
  const staging = mkdtempSync(join(dir, '.card-editor-'));
  try {
    writeFileSync(join(staging, 'descriptions.json'), format(descriptions));
    await validate(bundle, dir, staging);
    publish(dir, staging, revision);
    return loadCards({ dataDir: dir });
  } finally {
    rmSync(staging, { recursive: true, force: true });
  }
}
