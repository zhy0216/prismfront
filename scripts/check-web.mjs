import { createHash } from 'node:crypto';
import { lstatSync, readdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';

// 2dog 将 .NET 的原生模块改名为 godot.wasm，其他程序集保留启动清单中的文件名。
function verify(directory) {
  process.chdir(directory);
  const files = new Set([
    'index.html', 'prism.svg', 'OFL.txt', 'godot.js', 'godot.audio.worklet.js',
    'godot.audio.position.worklet.js', 'twodog.sizes.json', 'godot.pck.gz', 'godot.wasm.gz',
    '_framework/dotnet.js', '_framework/dotnet.boot.js', '_framework/Prismfront.wasm.gz',
    '_framework/Prismfront.Web.wasm.gz',
  ]);
  if (!readFileSync('index.html', 'utf8').includes('const TWODOG_PCK_GZ = true;'))
    throw Error('2dog 未启用 gzip 资源加载');
  const sizes = JSON.parse(readFileSync('twodog.sizes.json', 'utf8'));
  const boot = readFileSync('_framework/dotnet.boot.js', 'utf8');
  const json = boot.split('/*json-start*/')[1]?.split('/*json-end*/')[0];
  if (!json) throw Error('无法读取 .NET 启动清单');
  const { resources } = JSON.parse(json);
  const hashes = new Map();
  for (const group of Object.values(resources).filter(Array.isArray)) {
    for (const { name, hash } of group) {
      const path = name === 'dotnet.native.wasm' ? 'godot.wasm' : '_framework/' + name;
      const file = path.endsWith('.js') ? path : path + '.gz';
      files.add(file);
      if (hash) hashes.set(file, hash);
    }
  }

  // --deploy-only 也只允许上传完整的公开资源，避免混入本地配置或旧版产物。
  let bytes = 0;
  for (const entry of readdirSync('.', { recursive: true })) {
    const file = entry.replaceAll('\\', '/');
    const stat = lstatSync(file);
    if (file === '_framework' && stat.isDirectory()) continue;
    if (!files.delete(file) || !stat.isFile() || !stat.size) throw Error('异常文件 ' + file);
    if (stat.size > 25 * 1024 * 1024) throw Error('文件超过 Pages 的 25 MiB 上限 ' + file);
    bytes += stat.size;
    if (!file.endsWith('.gz')) continue;
    let data;
    try { data = gunzipSync(readFileSync(file)); }
    catch { throw Error('无法解压 ' + file); }
    if (file.startsWith('godot.') && sizes[file.slice(0, -3)] !== data.length)
      throw Error('解压大小与 2dog 清单不符 ' + file);
    if (hashes.has(file) && hashes.get(file) !== 'sha256-' + createHash('sha256').update(data).digest('base64'))
      throw Error('内容与 .NET 启动清单不符 ' + file);
  }
  if (files.size) throw Error('缺少文件 ' + [...files].join(', '));
  console.log('网页版校验通过  ' + (bytes / 1048576).toFixed(1) + ' MiB');
}

try {
  verify(process.argv[2]);
} catch (error) {
  console.error(error.message);
  process.exitCode = 1;
}
