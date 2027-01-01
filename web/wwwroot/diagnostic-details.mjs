// These allowlists are used by the page and checked independently at ingestion.
// Never turn a URL, message, function name, or arbitrary Error.name into a log field.
const modes = new Set(['unknown', 'menu', 'pve', 'hotseat', 'ranked', 'custom', 'replay', 'story', 'puzzle']);
const phases = new Set([
  'unknown', 'boot', 'menu', 'lobby', 'select', 'dialogue', 'lineup', 'gallery', 'deck', 'waiting',
  'draft', 'draft_setup', 'deploy', 'actions', 'choice', 'animation', 'combat', 'over',
]);
const exceptions = new Set([
  'Error', 'TypeError', 'RangeError', 'ReferenceError', 'SyntaxError', 'URIError', 'EvalError',
  'AggregateError', 'RuntimeError', 'CompileError', 'LinkError', 'DOMException', 'InvalidStateError',
  'IndexSizeError', 'SecurityError', 'NetworkError', 'AbortError', 'NotAllowedError', 'NotSupportedError',
  'QuotaExceededError', 'DataCloneError', 'OperationError', 'WebAssembly.Exception',
  'string', 'number', 'object', 'unknown',
]);
const scripts = new Set([
  'index.html', 'godot.js', 'bot.js', 'diagnostics.js', 'diagnostic-details.mjs', 'ai/worker.js',
  'godot.audio.worklet.js', 'godot.audio.position.worklet.js', '_framework/dotnet.js',
  '_framework/dotnet.boot.js', '_framework/dotnet.native.js', '_framework/dotnet.runtime.js',
]);
const coordinate = n => Number.isInteger(n) && n >= 0 && n <= 10_000_000;
const wasmPosition = (fn, offset) => coordinate(fn) && Number.isInteger(offset) && offset >= 0 && offset <= 0xffffffff;
export const isStackId = id => typeof id === 'string' && /^[a-f0-9]{16}$/.test(id);
export const isBuild = build => typeof build === 'string' && /^[a-f0-9]{12}$/.test(build);

export function gameContext(mode, phase) {
  return { mode: modes.has(mode) ? mode : 'unknown', phase: phases.has(phase) ? phase : 'unknown' };
}

// The browser can send this small snapshot even if the page and its worker die together.
export async function prepareCrashReport(report) {
  if (!report) return;
  const build = new URL(import.meta.url).searchParams.get('build');
  await report.initialize(1024);
  if (isBuild(build)) report.set('build', build);
  return ({ mode, phase }) => {
    const context = gameContext(mode, phase);
    report.set('mode', context.mode);
    report.set('phase', context.phase);
    report.set('uptime', String(Math.min(86400, Math.floor(performance.now() / 1000))));
  };
}

export function validContext({ mode, phase }) {
  return modes.has(mode) && phases.has(phase);
}

export function validFault({ exception, script, line, column, stackId, wasmFunction, wasmOffset }) {
  return exceptions.has(exception) && (scripts.has(script) || (script === 'unknown' && line === 0 && column === 0)) &&
    coordinate(line) && coordinate(column) && (stackId === '' || isStackId(stackId)) &&
    ((wasmFunction === null && wasmOffset === null) || wasmPosition(wasmFunction, wasmOffset));
}

function locationOf(url, line, column, origin) {
  if (typeof url !== 'string' || !url.startsWith(origin + '/play')) return null;
  const path = url.slice(origin.length).split(/[?#]/, 1)[0];
  if (path !== '/play' && !path.startsWith('/play/')) return null;
  const script = path === '/play' || path === '/play/' ? 'index.html' : path.slice('/play/'.length);
  if (!scripts.has(script)) return null;
  return { script, line: coordinate(line) ? line : 0, column: coordinate(column) ? column : 0 };
}

// Synchronous FNV-1a over fixed script labels and coordinates only. An error may
// be the last callback the game runs. Never hash or post the raw stack.
function fingerprint(frames) {
  if (!frames.length) return '';
  let hash = 0xcbf29ce484222325n;
  for (const c of frames.join('|')) {
    hash = BigInt.asUintN(64, (hash ^ BigInt(c.charCodeAt(0))) * 0x100000001b3n);
  }
  return hash.toString(16).padStart(16, '0');
}

function exceptionType(error) {
  if (typeof globalThis.WebAssembly?.Exception === 'function' && error instanceof WebAssembly.Exception)
    return 'WebAssembly.Exception';
  if (error instanceof Error || error instanceof DOMException) {
    const name = error.name;
    if (exceptions.has(name)) return name;
    return error instanceof DOMException ? 'DOMException' : 'Error';
  }
  return error != null && exceptions.has(typeof error) ? typeof error : 'unknown';
}

export function describeFault(error, event, origin) {
  let exception = 'unknown', stack;
  try {
    exception = exceptionType(error);
    if (error instanceof Error || error instanceof DOMException || exception === 'WebAssembly.Exception')
      stack = error.stack;
  } catch { /* Custom error accessors may throw. Keep the ErrorEvent coordinates. */ }
  let site;
  let wasmFunction = null, wasmOffset = null;
  const frames = [];
  // Chrome uses "at name (url:line:column)", Firefox/Safari "name@url:line:column".
  if (typeof stack === 'string') for (const raw of stack.slice(0, 8192).split('\n', 24)) {
    if (frames.length >= 8) break;
    const frame = raw.trim();
    if (!frame.startsWith('at ') && !frame.includes('@')) continue;
    const wasm = /(?:^at |\(|@)(wasm:\/\/wasm\/[a-f\d]+|https?:\/\/[^\s()]+):wasm-function\[(\d{1,8})\]:0x([a-f\d]{1,8})\)?$/i.exec(frame);
    if (wasm) {
      const module = wasm[1].split(/[?#]/, 1)[0];
      if (!module.startsWith('wasm://') && module !== origin + '/play/godot.wasm' &&
          module !== origin + '/play/godot.wasm.gz') continue;
      const fn = +wasm[2], offset = parseInt(wasm[3], 16);
      if (!wasmPosition(fn, offset)) continue;
      wasmFunction ??= fn;
      wasmOffset ??= offset;
      frames.push('wasm:' + fn + ':' + offset);
      continue;
    }
    const js = /(?:^at |\(|@)(https?:\/\/[^\s()]+):(\d{1,8}):(\d{1,8})\)?$/.exec(frame);
    if (!js) continue;
    const loc = locationOf(js[1], +js[2], +js[3], origin);
    if (!loc) continue;
    if (!site?.line) site = loc;
    frames.push(loc.script + ':' + loc.line + ':' + loc.column);
  }
  // Emscripten may rethrow every failure from quit_ at the same line. Prefer
  // the original stack's first game location, then fall back to the event.
  if (!site?.line) site = locationOf(event?.filename, event?.lineno, event?.colno, origin) ?? site;
  if (site?.line && !frames.length) frames.push(site.script + ':' + site.line + ':' + site.column);
  return {
    exception, script: site?.script ?? 'unknown', line: site?.line ?? 0, column: site?.column ?? 0,
    stackId: fingerprint(frames), wasmFunction, wasmOffset,
  };
}
