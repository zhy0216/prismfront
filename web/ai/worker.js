import { dotnet } from './_framework/dotnet.js';

async function start({ seed, difficulty, bundle, rules }) {
  const runtime = await dotnet.withResourceLoader((type, name, uri) => {
    if (!name.endsWith('.wasm')) return uri;
    return fetch(uri + '.gz').then(response => {
      if (!response.ok) throw Error('Failed to load the bot.');
      return new Response(response.body.pipeThrough(new DecompressionStream('gzip')),
        { headers: { 'Content-Type': 'application/wasm' } });
    });
  }).create();
  const { BotWorker } = await runtime.getAssemblyExports(runtime.getConfig().mainAssemblyName);
  BotWorker.Begin(seed, difficulty, bundle, rules);
  return BotWorker;
}

let bot;
// The runtime may reject several parallel downloads before create() settles.
self.onunhandledrejection = event => {
  event.preventDefault();
  postMessage(null);
};
self.onmessage = async ({ data }) => {
  try {
    if (!bot) {
      bot = start(data);
      await bot;
    } else {
      const api = await bot;
      postMessage(api.Choose(data.view, data.legal));
    }
  } catch {
    postMessage(null);
  }
};
