// Run against the static output of scripts/deploy-web.sh --build-only.
const assert = require('node:assert/strict');
const { chromium, expect } = require('@playwright/test');
const { cards } = require('../data/cards.json');

const root = new URL(process.argv[2] || 'http://127.0.0.1:8080/');

async function testPrism(browser) {
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, reducedMotion: 'no-preference' });
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.goto(root.href);
  const canvas = page.locator('canvas');
  await expect(page.locator('.panorama canvas')).toBeVisible();
  await expect(canvas).toHaveCSS('pointer-events', 'none');
  await page.locator('.portraits [data-hero="GREEN"]').click();
  await expect(page.locator('.panorama .prism')).toHaveAttribute('data-gem', 'GREEN');
  const scroll = id => page.locator(id).evaluate(el => el.scrollIntoView({ behavior: 'instant' }));
  await scroll('#guide');
  await expect(canvas).toHaveCount(0);
  await scroll('#faq');
  await expect(page.locator('.city-art canvas')).toBeVisible();
  for (const width of [621, 390]) {
    await page.setViewportSize({ width, height: 844 });
    await scroll('#faq');
    await expect(canvas).toBeInViewport({ ratio: 0.8 });
  }
  await scroll('#home');
  await expect(page.locator('.panorama canvas')).toBeVisible();
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await expect(canvas).toHaveCount(0);
  await page.emulateMedia({ reducedMotion: 'no-preference' });
  await expect(page.locator('.panorama canvas')).toBeVisible();
  assert.deepEqual(errors, []);
  await page.close();
}

async function screenshotPixels(page, clip) {
  const png = await page.screenshot({ clip });
  return page.evaluate(async src => {
    const image = new Image();
    image.src = src;
    await image.decode();
    const ctx = new OffscreenCanvas(image.width, image.height).getContext('2d');
    ctx.drawImage(image, 0, 0);
    return Array.from(ctx.getImageData(0, 0, image.width, image.height).data);
  }, 'data:image/png;base64,' + png.toString('base64'));
}

// Track the red beam in a strip of sky to the right of both rings at 1280 × 720.
// A static painting or idle animation cannot follow the pointer between these two heights.
async function redBeamHeight(page) {
  const clip = { x: 1130, y: 130, width: 24, height: 160 };
  const data = await screenshotPixels(page, clip);
  let weight = 0, moment = 0;
  for (let i = 0; i < data.length; i += 4) {
    const red = Math.max(0, data[i] - Math.max(data[i + 1], data[i + 2]) - 30);
    weight += red;
    moment += red * Math.floor(i / 4 / clip.width);
  }
  return clip.y + moment / weight;
}

async function testSite(browser) {
  const page = await browser.newPage({ viewport: { width: 1280, height: 720 }, reducedMotion: 'reduce' });
  const errors = [];
  const requests = [];
  page.on('pageerror', error => errors.push(error.message));
  page.on('request', request => requests.push(request.url()));
  page.on('response', response => {
    if (response.status() >= 400) errors.push(response.status() + ' ' + response.url());
  });
  await page.goto(root.href);
  assert.equal(requests.some(url => /\/play\/|\.mp[34]$|\.wasm|\.pck/.test(url)), false,
    '首页不应预加载游戏、音乐或视频');
  const find = selector => page.locator(selector);

  await expect(find('canvas')).toHaveCount(0);
  assert.ok(!requests.some(url => url.endsWith('/prism.glsl')), '减少动态效果时应保留静态插画');
  await expect(find('link[rel=icon]')).toHaveAttribute('href', 'prism.svg');
  for (const area of ['header .brand', '.intro h1', 'footer .brand']) {
    await expect(find(area + ' .crest')).toHaveAttribute('src', 'prism.svg');
    await expect(find(area + ' img[alt*="棱镜前线"]')).toHaveAttribute('src', 'wordmark.svg');
    await find(area + ' img').evaluateAll(images => Promise.all(images.map(image => image.decode())));
  }

  await find('.music').click();
  await expect(find('.music')).toHaveAttribute('aria-pressed', 'true', { timeout: 30000 });
  await find('.watch').click();
  await page.waitForFunction(() => document.querySelector('video').currentTime > 0);
  await expect(find('audio')).toHaveJSProperty('paused', true);
  await page.keyboard.press('Escape');
  await expect(find('video')).toHaveJSProperty('paused', true);
  await expect(find('audio')).toHaveJSProperty('paused', false);
  await find('.music').click();

  await find('.portraits button').first().focus();
  await page.keyboard.press('ArrowRight');
  await expect(find('.hero-name strong')).toHaveText('燎火汗王');
  assert.ok(!requests.some(url => url.includes('/images/PF1_HERO_')), '进入图鉴前不应加载英雄插画');
  await find('.hero-name').click();
  await expect(find('.identity h3')).toHaveText('燎火汗王');
  await expect(find('.painting')).toHaveAttribute('src', 'images/PF1_HERO_RED.webp');
  await find('.illustration').click();
  await expect(find('dialog img')).toHaveAttribute('src', new URL('images/PF1_HERO_RED.webp', root).href);
  await find('dialog img').evaluate(image => image.decode());
  await find('.close').click();
  const ids = new Set();
  for (const button of await find('.factions button').all()) {
    await button.click();
    const color = await button.getAttribute('data-faction');
    const faction = Object.values(cards).filter(({ data }) => data.kind === 'hero' && data.colors[0] === color);
    await expect(find('.roster button')).toHaveCount(faction.length);
    for (const hero of await find('.roster button').all()) {
      await hero.click();
      const id = 'PF1_HERO_' + await hero.getAttribute('data-id');
      ids.add(id);
      const { data, script, set } = cards[id];
      assert.equal(data.colors[0], color);
      await expect(find('.identity h3')).toHaveText(data.name.zh);
      await expect(find('.painting')).toHaveAttribute('src', 'images/' + id + '.webp');
      await find('.painting').evaluate(image => image.decode());
      await expect(hero.locator('span')).toHaveCSS('background-image', /\/images\/[a-z]+\.webp/);
      await expect(find('.bio dd')).toHaveText([script.passive, script.active].filter(Boolean).map(skill => skill.text));
      const price = find('.bio dt small');
      if (script.active) await expect(price).toHaveText(script.active.cost + ' 魔力 · 冷却 ' + script.active.cooldown + ' 轮');
      else await expect(price).toHaveCount(0);
      const guide = new URL(await find('.card-guide').getAttribute('href'), root);
      const pdfPage = set === 'greyroad' ? 7 : ({ red: 1, green: 2, blue: 3 })[data.colors[0]] + (set === 'rising' ? 3 : 0);
      assert.equal(guide.href, new URL('hero-cards.pdf#page=' + pdfPage, root).href);
    }
  }
  assert.deepEqual(ids, new Set(Object.keys(cards).filter(id => cards[id].data.kind === 'hero')));
  await find('.factions [data-faction="blue"]').click();
  await find('.roster [data-id="TEMPEST"]').click();
  await expect(find('.identity h3')).toHaveText('天穹蓄雷者');
  const pdf = await page.request.get(new URL('hero-cards.pdf', root).href);
  assert.equal((await pdf.body()).subarray(0, 5).toString(), '%PDF-');

  await find('nav a[href="#guide"]').click();
  await expect(find('[data-shot="deck-editor"] p')).toContainText('7 至 8 种专属卡');
  for (const step of await find('.steps details').all()) {
    if (!await step.evaluate(element => element.open)) await step.locator('summary').click();
    const path = 'images/' + await step.getAttribute('data-shot') + '.webp';
    await expect(find('.screenshot img')).toHaveAttribute('src', path);
    await find('.screenshot').click();
    await expect(find('dialog img')).toHaveAttribute('src', new URL(path, root).href);
    await find('dialog img').evaluate(image => image.decode());
    await find('.close').click();
  }

  await page.setViewportSize({ width: 390, height: 844 });
  await find('.menu').click();
  await find('nav a[href="#faq"]').click();
  await expect(find('nav')).toBeHidden();
  await find('#faq summary').last().click();
  await expect(find('#faq details p').last()).toBeVisible();
  await find('footer a').click();
  for (const [width, height] of [[320, 480], [390, 844], [621, 844], [768, 1024], [740, 550], [844, 390], [1280, 720]]) {
    await page.setViewportSize({ width, height });
    assert.ok(await page.evaluate(() => {
      const intro = document.querySelector('.intro').getBoundingClientRect();
      const picker = document.querySelector('.featured').getBoundingClientRect();
      const portraits = [...document.querySelectorAll('.roster button')].map(b => b.getBoundingClientRect());
      if (!portraits.every(p => p.width > 0 && p.left >= 0 && p.right <= innerWidth)) return false;
      if (!portraits.every(p => p.height === portraits[0].height) || portraits.at(-1).top !== portraits.at(-2).top) return false;
      return document.documentElement.scrollWidth <= innerWidth && picker.bottom <= innerHeight &&
        (intro.bottom <= picker.top || intro.right <= picker.left);
    }), '首页布局溢出或遮挡 ' + width + '×' + height);
  }

  await page.addInitScript(() => {
    window.addEventListener('2dog:frame', event => { window.framesDrawn = event.detail; });
  });
  await find('.intro .start').click();
  await page.waitForURL(new URL('play/', root).href);
  await page.waitForFunction(() => window.framesDrawn >= 2, null, { timeout: 90000 });
  await expect(find('#canvas')).toBeVisible();
  await expect(find('#boot')).toHaveCount(0);
  await page.waitForFunction(() => Number.isFinite(window.prismFrame));
  assert.deepEqual(await page.evaluate(() => [window.prismMode, window.prismPhase]), ['menu', 'menu']);
  const pulse = await page.evaluate(() => window.prismFrame);
  await page.waitForFunction(previous => window.prismFrame > previous, pulse);
  await page.keyboard.press('Escape');
  await page.mouse.move(1152, 72);
  await expect.poll(() => redBeamHeight(page), { timeout: 20000 }).toBeLessThan(190);
  await page.mouse.move(1152, 648);
  await expect.poll(() => redBeamHeight(page), { timeout: 20000 }).toBeGreaterThan(210);
  assert.ok(requests.some(url => /\/play\/diagnostics\.js\?build=[a-f0-9]{12}$/.test(url)));
  assert.ok(requests.some(url => /\/play\/diagnostic-details\.mjs\?build=[a-f0-9]{12}$/.test(url)));
  assert.ok(!requests.includes(new URL('play/diagnostics', root).href), '正常游玩不应上传心跳');
  assert.ok(!requests.some(url => url.includes('/play/ai/')), '主菜单不应下载人机对战模块');
  await testStory(page, requests);
  await page.goBack();
  await expect(find('.intro .start')).toBeVisible();
  assert.deepEqual(errors, []);
  await page.close();
}

// The menu is already open at 1280 × 720. Solve the first puzzle with real input,
// then reload the game to check persistent progress and the separate image requests.
async function testStory(page, requests) {
  const art = () => requests.filter(url => url.startsWith(new URL('play/story/', root).href))
    .map(url => url.split('/').at(-1));
  const click = async (x, y, delay) => {
    await page.mouse.click(x * .8, y * .8, { delay: 90 });
    const frame = await page.evaluate(() => window.prismFrame);
    await page.waitForFunction(t => window.prismFrame >= t, frame + delay);
  };
  assert.deepEqual(art(), [], '主菜单不应下载故事插画');
  await click(352, 464, 650);
  await expect.poll(art).toEqual(['bridge.webp']);
  assert.deepEqual(await page.evaluate(() => [window.prismMode, window.prismPhase]), ['story', 'select']);
  await click(1160, 825, 1100); // 直接解谜
  // The first hint has no spaces. Check the continuation line inside the dark dialog.
  await click(1204, 59, 550);
  const line = await screenshotPixels(page, { x: 342, y: 341, width: 162, height: 21 });
  assert.ok(line.filter((v, i) => i % 4 === 0 && v > 150).length > 50, '长中文提示应换行显示');
  await click(944, 589, 500); // 返回战场
  await click(800, 718, 350);
  await click(1164, 463, 1500); // 青锋螳螂守第六格
  await click(1420, 767, 3300);
  assert.deepEqual(art(), ['bridge.webp']);
  await page.reload();
  await page.waitForFunction(() => window.framesDrawn >= 2 && Number.isFinite(window.prismFrame) &&
    !document.querySelector('#boot'), null, { timeout: 90000 });
  await page.keyboard.press('Escape');
  await page.waitForFunction(t => window.prismFrame >= t, await page.evaluate(() => window.prismFrame + 1000));
  await click(352, 464, 650);
  await expect.poll(art).toEqual(['bridge.webp', 'kite.webp']);
  assert.ok(!requests.some(url => url.includes('/play/ai/')), '故事模式不应启动人机对战');
  console.log('WEB_STORY_OK');
}

async function testTouchStart(browser) {
  const page = await browser.newPage({ viewport: { width: 844, height: 390 }, hasTouch: true });
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  await page.goto(new URL('play/', root).href);
  await page.waitForFunction(() => !document.querySelector('#boot') && Number.isFinite(window.prismFrame),
    null, { timeout: 90000 });
  // The virtual keyboard must allow selection even before the player chooses guest mode.
  const field = page.locator('input[inputmode=email]');
  await expect(field).toBeVisible();
  assert.equal(await field.evaluate(input => input.selectionStart), 0);
  await page.touchscreen.tap(367, 256); // 游客继续
  await expect(field).toHaveCount(0);
  // Hold the first painting past the entrance fade. It must still appear without input.
  const scene = new URL('play/story/pass.webp', root).href; // 借影开道
  const art = Promise.withResolvers();
  await page.route(scene, async route => { await art.promise; await route.continue(); });
  await page.touchscreen.tap(228, 285); // 未开始故事也能进入谜题模式
  await page.waitForFunction(() => window.prismMode === 'puzzle' && window.prismPhase === 'select');
  await page.waitForFunction(t => window.prismFrame >= t, await page.evaluate(() => window.prismFrame + 1200));
  const sky = () => screenshotPixels(page, { x: 600, y: 60, width: 8, height: 8 });
  const fallback = await sky();
  const response = page.waitForResponse(scene);
  art.resolve();
  assert.ok((await response).ok());
  await expect.poll(sky).not.toEqual(fallback);
  await testPuzzleRendering(page);
  assert.deepEqual(errors, []);
  await page.close();
  console.log('WEB_TOUCH_OK');
}

// Track the IDs Emscripten passes to the real WebGL context. In the old runtime
// every deletion had a new ID, so even a stationary catalogue grew without limit.
async function testPuzzleRendering(page) {
  const samples = await page.evaluateHandle(() => {
    const gl = document.querySelector('#canvas').getContext('webgl2');
    return ['deleteBuffer', 'deleteVertexArray', 'deleteSync'].map(method => {
      const remove = gl[method];
      const sample = { method, ids: new Set(), count: 0, restore() { gl[method] = remove; } };
      gl[method] = function (object) {
        if (object?.name) {
          sample.ids.add(object.name);
          sample.count++;
        }
        return remove.call(this, object);
      };
      return sample;
    });
  });
  // Move in and out of the second tile to force fresh draw commands.
  for (let i = 0; i < 24; i++) {
    await page.mouse.move(i % 2 ? 240 : 205, 117);
    await page.evaluate(() => new Promise(requestAnimationFrame));
  }
  const results = await samples.evaluate(async samples => {
    const active = samples.map(({ method, ids, count }) => ({ method, distinct: ids.size, count }));
    for (let i = 0; i < 40; i++) await new Promise(requestAnimationFrame);
    for (const sample of samples) sample.restore();
    return active.map((sample, i) => ({ ...sample, idle: samples[i].count - sample.count }));
  });
  await samples.dispose();
  for (const { method, distinct, count, idle } of results) {
    assert.ok(count > 0 && distinct * 2 < count, `${method} 使用了 ${distinct} 个编号，释放 ${count} 次`);
    // Allow the last pointer movement to finish drawing. Sync fences continue every frame.
    if (method !== 'deleteSync') assert.ok(idle <= distinct, `选关页静止后仍调用 ${method} ${idle} 次`);
  }
  await page.touchscreen.tap(616, 356); // 静止后仍能开始挑战
  await page.waitForFunction(() => window.prismMode === 'puzzle' && window.prismPhase === 'actions');
  console.log('WEB_PUZZLE_RENDERING_OK');
}

async function testBattle(browser) {
  const page = await browser.newPage({ viewport: { width: 960, height: 540 } });
  const url = new URL('play/', root).href;
  const errors = [];
  page.on('pageerror', error => errors.push(error.message));
  // Start a fixed hand through the existing Godot command line, without a production test hook.
  await page.route(url, async route => {
    const response = await route.fetch();
    // This opening still requires a target choice after the bot answers 霜镜风暴.
    const args = ['--', 'pve', '--preset=blue', '--seed=84', '--difficulty=insane'];
    const body = (await response.text()).replace('engine.startGame({})',
      'engine.startGame({args:' + JSON.stringify(args) + '})');
    await route.fulfill({ response, body });
  });
  await page.addInitScript(() => {
    const post = Worker.prototype.postMessage;
    window.moves = {};
    Worker.prototype.postMessage = function (message, ...options) {
      if (message.view && message.legal) {
        const { seq } = JSON.parse(message.view);
        this.addEventListener('message', event => { moves[seq] = JSON.parse(event.data); }, { once: true });
        // Hold a real search past the reveal delay even on a very fast machine.
        if (seq === 3) {
          window.searchStart = window.prismFrame;
          window.release = () => post.call(this, message, ...options);
          return;
        }
      }
      return post.call(this, message, ...options);
    };
  });
  const [worker] = await Promise.all([
    page.waitForEvent('worker', { predicate: w => w.url() === new URL('ai/worker.js', url).href, timeout: 90000 }),
    page.goto(url),
  ]);
  await page.waitForFunction(() => !document.querySelector('#boot') && Number.isFinite(window.prismFrame),
    null, { timeout: 90000 });
  await page.waitForFunction(() => window.prismMode === 'pve' && window.prismPhase === 'deploy');
  const click = (x, y) => page.mouse.click(x * .6, y * .6, { delay: 80 });
  await click(1362, 694); // Auto-deploy.
  await page.keyboard.press('Space');
  await page.waitForFunction(() => moves[1]?.t === 'deploy');
  const pulse = await page.evaluate(() => window.prismFrame);
  await page.waitForFunction(t => window.prismFrame >= t + 2500, pulse);
  await page.mouse.move(570, 423);
  await page.waitForTimeout(350);
  await click(950, 705); // 霜镜风暴
  await page.waitForFunction(() => window.prismFrame >= window.searchStart + 1500);
  await page.evaluate(() => window.release());
  await page.waitForFunction(() => moves[4]?.t === 'respond');
  assert.equal(await page.evaluate(() => moves[3].t), 'play_card');
  await page.keyboard.press('Escape');
  await page.waitForTimeout(250);
  await Promise.all([worker.waitForEvent('close'), click(950, 548)]);
  assert.deepEqual(errors, []);
  await page.close();
  console.log('WEB_BATTLE_OK');
}

// Inject a one-off rendering failure only on loopback and intercept the dedicated
// worker's requests. No synthetic faults should ever go to production.
async function testStall(browser) {
  if (!['127.0.0.1', 'localhost', '[::1]'].includes(root.hostname)) return;
  const page = await browser.newPage({ viewport: { width: 960, height: 540 }, serviceWorkers: 'block' });
  const reports = [];
  await page.context().route(new URL('play/diagnostics', root).href, async route => {
    reports.push(route.request().postDataJSON());
    await route.fulfill({ status: 204 });
  });
  await page.addInitScript(() => {
    const gl = WebGL2RenderingContext.prototype;
    for (const name of ['drawElements', 'drawElementsInstanced', 'drawArrays', 'drawArraysInstanced']) {
      const draw = gl[name];
      gl[name] = function (...args) {
        if (window.breakRender) {
          window.breakRender = false;
          throw new Error('private@example.com');
        }
        return Reflect.apply(draw, this, args);
      };
    }
  });
  await page.goto(new URL('play/', root).href);
  await page.waitForFunction(() => !document.querySelector('#boot') && Number.isFinite(window.prismFrame),
    null, { timeout: 90000 });
  await page.evaluate(() => { window.breakRender = true; });
  await expect.poll(() => reports.map(r => r.kind), { timeout: 25000 }).toEqual(['js_error', 'game_stall']);
  const [error, stall] = reports;
  assert.equal(JSON.stringify(reports).includes('private'), false);
  assert.equal(error.reason, 'other');
  assert.equal(error.exception, 'Error');
  assert.equal(error.script, '_framework/dotnet.native.js');
  assert.ok(error.line > 0 && error.column > 0);
  const source = await page.request.get(new URL('play/' + error.script, root).href);
  assert.match((await source.text()).split('\n')[error.line - 1], /draw(?:Arrays|Elements)/);
  assert.ok(Number.isInteger(error.wasmFunction) && Number.isInteger(error.wasmOffset));
  assert.match(error.stackId, /^[a-f0-9]{16}$/);
  assert.equal(stall.relatedStackId, error.stackId);
  assert.equal(stall.build, error.build);
  assert.ok(stall.gap >= 10);
  for (const event of reports) assert.deepEqual([event.mode, event.phase], ['menu', 'menu']);
  await page.close();
  console.log('WEB_STALL_OK');
}

(async () => {
  const browser = await chromium.launch({ args: ['--enable-unsafe-swiftshader', '--use-angle=swiftshader'] });
  try {
    await testPrism(browser);
    await testSite(browser);
    await testTouchStart(browser);
    await testBattle(browser);
    await testStall(browser);
    console.log('WEB_TESTS_OK');
  }
  finally { await browser.close(); }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
