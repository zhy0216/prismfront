import { copyFileSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

// 与 ui/CardLibrary.cs 中的图集相同，逐行从左向右读取。
const portraits = {
  academy: ['STAR', 'VOID', 'MIRROR', 'FROST'], tide: ['BLUE'],
  khanate: ['FALCON', 'FORGE', 'BREACH', 'SUN'], ember: ['RED'],
  council: ['DUEL', 'BRIAR', 'MOON', 'SPRING'], grove: ['GREEN'],
  rising: [
    'TIGER', 'RIDER', 'BULL', 'KITE', 'LIONESS',
    'HERBALIST', 'HERON', 'SHELL', 'STAG', 'PANTHER',
    'ECLIPSE', 'SURF', 'CLOCK', 'TEMPEST', 'WHALE',
  ],
};

const siteAssets = [
  'site.css', 'site.js', 'heading.woff2', 'duel.mp4', 'citadel.mp3',
  ...['queen', 'khan', 'sage', 'citadel', 'deck-editor', 'deploy-filled',
    'twilight-forecast', ...Object.keys(portraits)].map(name => 'images/' + name + '.webp'),
];

export const heroIds = Object.values(portraits).flat();

const shared = {
  'prism.svg': 'assets/prism.svg',
  'wordmark.svg': 'assets/wordmark.svg',
  'OFL.txt': 'assets/fonts/OFL.txt',
  'hero-cards.pdf': 'docs/英雄与专属卡.pdf',
};
for (const id of heroIds) {
  const file = 'PF1_HERO_' + id + '.webp';
  shared['images/' + file] = 'assets/heroes/' + file;
}

export const siteFiles = ['index.html', ...siteAssets, ...Object.keys(shared)];

function heroData() {
  const { cards } = JSON.parse(readFileSync('data/cards.json', 'utf8'));
  const descriptions = JSON.parse(readFileSync('data/descriptions.json', 'utf8'));
  const heroes = {};
  for (const [atlas, ids] of Object.entries(portraits)) {
    ids.forEach((id, cell) => {
      const { data, script } = cards['PF1_HERO_' + id];
      const signature = cards[data.signature].data;
      const { name, text, cost, cooldown } = script.active;
      heroes[id] = {
        atlas, cell, columns: ids.length > 4 ? 4 : 2,
        name: data.name.zh, color: data.colors[0], theme: data.theme, stats: data.tags,
        page: ['red', 'green', 'blue'].indexOf(data.colors[0]) + (atlas === 'rising' ? 4 : 1),
        passive: { name: script.passive.name, text: script.passive.text },
        active: { name, text, cost, cooldown },
        signature: { name: signature.name.zh, text: descriptions[data.signature], cost: signature.cost },
      };
    });
  }
  return JSON.stringify(heroes).replaceAll('<', '\\u003c');
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const out = process.argv[2];
  if (!out) throw Error('请指定官网输出目录');
  const html = readFileSync('web/site/index.html', 'utf8').replace('{{HERO_DATA}}', () => heroData());
  mkdirSync(join(out, 'images'), { recursive: true });
  for (const file of siteAssets) copyFileSync(join('web/site', file), join(out, file));
  for (const [file, source] of Object.entries(shared)) copyFileSync(source, join(out, file));
  writeFileSync(join(out, 'index.html'), html);
}
