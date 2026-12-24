import { readFileSync } from 'node:fs';

// data.art is a logical name. Both editors use the game's atlas order and column counts.
export function cardArt(heroDirectory = '/assets/heroes/') {
  const art = {};
  const source = readFileSync(new URL('../../ui/CardLibrary.cs', import.meta.url), 'utf8');
  for (const [, atlas, cells] of source.matchAll(/\["([a-z0-9_-]+)"\]\s*=\s*\[([^\]]+)\]/g)) {
    const ids = JSON.parse('[' + cells + ']');
    const columns = ids.length > 4 ? 4 : 2;
    ids.forEach((cell, index) => {
      if (cell == null) return;
      const id = 'PF1_' + cell;
      art[id] = { atlas, columns, index };
      if (cell.startsWith('HERO_')) art[id].illustration = heroDirectory + id + '.webp';
    });
  }
  return art;
}
