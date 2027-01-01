import { createHash } from 'node:crypto';
import { lstatSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { heroIds, siteFiles } from './build-site.mjs';

// 2dog 将 .NET 的原生模块改名为 godot.wasm，其他程序集保留启动清单中的文件名。
function verify(directory, stamp) {
  process.chdir(directory);
  const gameFiles = [
    'index.html', 'diagnostics.js', 'diagnostic-details.mjs', 'godot.js', 'godot.audio.worklet.js',
    'godot.audio.position.worklet.js', 'twodog.sizes.json', 'godot.pck.gz', 'godot.wasm.gz',
    '_framework/dotnet.js', '_framework/dotnet.boot.js', '_framework/dotnet.native.js', '_framework/Prismfront.wasm.gz',
    '_framework/Prismfront.Web.wasm.gz', 'bot.js', 'ai/worker.js',
    'ai/_framework/dotnet.js', 'ai/_framework/dotnet.boot.js',
    'ai/_framework/Prismfront.Web.Bot.wasm.gz', 'ai/_framework/Prismfront.Bot.wasm.gz',
    'ai/_framework/Prismfront.Game.wasm.gz',
  ];
  const files = new Set([...siteFiles, ...gameFiles.map(file => 'play/' + file)]);
  const chapters = JSON.parse(readFileSync(new URL('../data/story.json', import.meta.url), 'utf8'));
  const scenes = new Set(chapters.flatMap(chapter => [
    chapter.scene, ...[...chapter.intro, ...chapter.outro].map(line => line.scene).filter(Boolean),
  ]));
  for (const name of ['puzzles', 'hero-puzzles']) {
    const puzzles = JSON.parse(readFileSync(new URL(`../data/${name}.json`, import.meta.url), 'utf8'));
    for (const puzzle of puzzles) scenes.add(puzzle.scene);
  }
  const storyArt = createHash('sha256');
  for (const scene of scenes) {
    if (!/^[a-z0-9-]+$/.test(scene)) throw Error('异常场景名 ' + scene);
    const file = 'play/story/' + scene + '.webp';
    files.add(file);
    const image = readFileSync(file);
    if (image.toString('ascii', 0, 4) !== 'RIFF' || image.toString('ascii', 8, 12) !== 'WEBP' ||
        image.readUInt32LE(4) + 8 !== image.length) throw Error('故事插画损坏 ' + file);
    storyArt.update(file).update(image);
  }
  const home = readFileSync('index.html', 'utf8');
  if (!home.includes('href="play/"')) throw Error('官网缺少游戏入口');
  const data = home.match(/<script type="application\/json" id="hero-data">([^<]+)<\/script>/)?.[1];
  const heroes = JSON.parse(data || '{}');
  for (const id of heroIds) {
    const hero = heroes[id];
    if (!hero?.name || [hero.passive, hero.active].some(skill => skill !== null && (!skill?.name || !skill?.text)))
      throw Error('官网英雄数据不完整 ' + id);
  }
  const html = readFileSync('play/index.html', 'utf8');
  if (!html.includes('const TWODOG_PCK_GZ = true;'))
    throw Error('2dog 未启用 gzip 资源加载');
  const sizes = JSON.parse(readFileSync('play/twodog.sizes.json', 'utf8'));
  const hashes = new Map();
  function manifest(dir) {
    const boot = readFileSync(dir + '/_framework/dotnet.boot.js', 'utf8');
    const json = boot.split('/*json-start*/')[1]?.split('/*json-end*/')[0];
    if (!json) throw Error('无法读取 .NET 启动清单 ' + dir);
    const { resources } = JSON.parse(json);
    for (const group of Object.values(resources).filter(Array.isArray)) {
      for (const { name, hash } of group) {
        const path = dir === 'play' && name === 'dotnet.native.wasm' ? 'godot.wasm' : '_framework/' + name;
        const file = dir + '/' + (path.endsWith('.js') ? path : path + '.gz');
        files.add(file);
        if (hash) hashes.set(file, hash);
      }
    }
    return boot;
  }
  const boot = manifest('play');
  const botBoot = manifest('play/ai');
  // The .NET boot manifest lists the native JS module without a content hash.
  const native = readFileSync('play/_framework/dotnet.native.js', 'utf8');
  if (!native.includes('function recycleWebGLIds(')) throw Error('游戏运行时缺少 WebGL 资源编号复用逻辑');

  // --deploy-only 也只允许上传完整的公开资源，避免混入本地配置或旧版产物。
  let bytes = 0;
  for (const entry of readdirSync('.', { recursive: true })) {
    const file = entry.replaceAll('\\', '/');
    const stat = lstatSync(file);
    if (['images', 'play', 'play/story', 'play/_framework', 'play/ai', 'play/ai/_framework'].includes(file) && stat.isDirectory()) continue;
    if (!files.delete(file) || !stat.isFile() || !stat.size) throw Error('异常文件 ' + file);
    if (stat.size > 25 * 1024 * 1024) throw Error('文件超过 Pages 的 25 MiB 上限 ' + file);
    bytes += stat.size;
    if (!file.endsWith('.gz')) continue;
    let data;
    try { data = gunzipSync(readFileSync(file)); }
    catch { throw Error('无法解压 ' + file); }
    if (file.startsWith('play/godot.') && sizes[file.slice('play/'.length, -3)] !== data.length)
      throw Error('解压大小与 2dog 清单不符 ' + file);
    if (hashes.has(file) && hashes.get(file) !== 'sha256-' + createHash('sha256').update(data).digest('base64'))
      throw Error('内容与 .NET 启动清单不符 ' + file);
  }
  if (files.size) throw Error('缺少文件 ' + [...files].join(', '));

  // Stamp the actual game bundle, so even a tab opened before a deploy reports its own build.
  const template = html.replace(/(diagnostics\.js|diagnostic-details\.mjs)\?build=[a-f0-9]{12}/g, '$1?build=__BUILD__');
  const build = createHash('sha256').update(template).update(boot).update(native).update(readFileSync('play/godot.js'))
    .update(botBoot).update(readFileSync('play/bot.js')).update(readFileSync('play/ai/worker.js'))
    .update(readFileSync('play/diagnostics.js')).update(readFileSync('play/diagnostic-details.mjs'))
    .update(readFileSync('play/godot.pck.gz')).update(storyArt.digest())
    .digest('hex').slice(0, 12);
  const stamped = template.replaceAll('__BUILD__', build);
  for (const file of ['diagnostics.js', 'diagnostic-details.mjs'])
    if (!stamped.includes(file + '?build=' + build)) throw Error('缺少游戏诊断脚本 ' + file);
  if (stamp) writeFileSync('play/index.html', stamped);
  else if (html !== stamped) throw Error('游戏版本标识与发布包不符');
  console.log('网页版校验通过  ' + (bytes / 1048576).toFixed(1) + ' MiB  build ' + build);
}

try {
  verify(process.argv[2], process.argv[3] === '--stamp');
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
