import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { cardArt } from './card-editor/art.mjs';
import { loadCards } from './card-editor/storage.mjs';

const read = file => readFileSync(file, 'utf8');
const cache = resolve('build/admin-atlases');
const output = resolve('build/admin');
const encoder = 'scripts/card-editor/encode-atlases.gd';
const encoderSource = read(encoder);
mkdirSync(cache, { recursive: true });
writeFileSync('build/.gdignore', '', { flag: 'a' });
const out = mkdtempSync(resolve('build/.admin-'));
const copy = (from, to) => copyFileSync(from, join(out, to));
const write = (to, data) => writeFileSync(join(out, to), data);

function build() {
  const { bundle, descriptions, revision } = loadCards();
  const art = cardArt('/admin/assets/heroes/');
  const atlases = new Map();
  const encode = [];
  for (const dir of ['fonts', 'heroes', 'cards']) mkdirSync(join(out, 'assets', dir), { recursive: true });
  for (const id of Object.keys(bundle.cards)) {
    if (!art[id] || !descriptions[id]) throw Error('请检查卡图映射和卡牌文案 ' + id);
    const { illustration, atlas } = art[id];
    if (illustration) copy('assets/heroes/' + id + '.webp', 'assets/heroes/' + id + '.webp');
    if (!atlases.has(atlas)) {
      const digest = createHash('sha256').update(encoderSource).update(readFileSync('assets/cards/' + atlas + '.png'))
        .digest('hex').slice(0, 12);
      const file = atlas + '-' + digest + '.webp';
      if (!existsSync(join(cache, file))) encode.push(atlas);
      atlases.set(atlas, file);
    }
    art[id].src = '/admin/assets/cards/' + atlases.get(atlas);
  }
  if (encode.length) {
    execFileSync(process.env.GODOT_BIN || 'godot', ['--headless', '-s', encoder, '--', cache, ...encode],
      { stdio: 'inherit' });
    for (const atlas of encode) renameSync(join(cache, atlas + '.webp'), join(cache, atlases.get(atlas)));
  }
  for (const file of atlases.values()) copy(join(cache, file), 'assets/cards/' + file);
  write('catalog.json', JSON.stringify({ bundle, descriptions, revision, art }));

  // Keep the local editor shell and controls shared. Only ship browser files.
  for (const file of ['prism.svg', 'wordmark.svg', 'fonts/Serif-Bold.otf']) copy('assets/' + file, 'assets/' + file);
  copy('web/site/images/queen.webp', 'assets/queen.webp');
  copy('assets/fonts/OFL.txt', 'assets/fonts/OFL.txt');
  for (const file of ['editor.js', 'skills.mjs', 'skill-editor.js']) copy('scripts/card-editor/' + file, file);
  for (const file of ['login.js', 'login.css', 'admin.js', 'admin.css', 'changes.mjs', 'export.mjs']) copy('web/admin/' + file, file);
  const form = read('web/admin/login-form.html');
  write('login.html', read('web/admin/login.html').replace('<!-- login -->', form));
  const panels = read('web/admin/panels.html').replace('<!-- login -->', form);
  const preload = ['skill-editor.js', 'skills.mjs', 'admin.js', 'changes.mjs', 'export.mjs', 'login.js']
    .map(file => '  <link rel="modulepreload" href="/admin/' + file + '">').join('\n');
  const html = read('scripts/card-editor/index.html').replaceAll('="/', '="/admin/')
    .replaceAll('卡牌编辑器', '卡牌建议').replace('保存卡牌', '保存建议')
    .replace('</head>', '  <link rel="stylesheet" href="/admin/admin.css">\n' + preload + '\n</head>')
    .replace('</body>', panels + '\n</body>');
  write('editor.html', html);
  write('editor.css', read('scripts/card-editor/editor.css').replace('url(/assets/', 'url(/admin/assets/'));
  console.log('后台构建完成  ' + Object.keys(bundle.cards).length + ' 张卡 · ' + bundle.bundleId);
}

try {
  build();
  rmSync(output, { recursive: true, force: true });
  renameSync(out, output);
} finally {
  rmSync(out, { recursive: true, force: true });
}
