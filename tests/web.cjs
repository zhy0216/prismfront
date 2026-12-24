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

// Track the red beam in a strip of sky to the right of both rings at 1280 × 720.
// A static painting or idle animation cannot follow the pointer between these two heights.
async function redBeamHeight(page) {
  const clip = { x: 1130, y: 130, width: 24, height: 160 };
  const png = await page.screenshot({ clip });
  return page.evaluate(async ({ src, y }) => {
    const image = new Image();
    image.src = src;
    await image.decode();
    const ctx = new OffscreenCanvas(image.width, image.height).getContext('2d');
    ctx.drawImage(image, 0, 0);
    const { data } = ctx.getImageData(0, 0, image.width, image.height);
    let weight = 0, moment = 0;
    for (let i = 0; i < data.length; i += 4) {
      const red = Math.max(0, data[i] - Math.max(data[i + 1], data[i + 2]) - 30);
      weight += red;
      moment += red * Math.floor(i / 4 / image.width);
    }
    return y + moment / weight;
  }, { src: 'data:image/png;base64,' + png.toString('base64'), y: clip.y });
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
      const pdfPage = ({ red: 1, green: 2, blue: 3 })[data.colors[0]] + (set === 'rising' ? 3 : 0);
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
  const pulse = await page.evaluate(() => window.prismFrame);
  await page.waitForFunction(previous => window.prismFrame > previous, pulse);
  await page.keyboard.press('Escape');
  await page.mouse.move(1152, 72);
  await expect.poll(() => redBeamHeight(page), { timeout: 20000 }).toBeLessThan(190);
  await page.mouse.move(1152, 648);
  await expect.poll(() => redBeamHeight(page), { timeout: 20000 }).toBeGreaterThan(210);
  assert.ok(requests.some(url => /\/play\/diagnostics\.js\?build=[a-f0-9]{12}$/.test(url)));
  assert.ok(!requests.includes(new URL('play/diagnostics', root).href), '正常游玩不应上传心跳');
  await page.goBack();
  await expect(find('.intro .start')).toBeVisible();
  assert.deepEqual(errors, []);
  console.log('WEB_TESTS_OK');
}

(async () => {
  const browser = await chromium.launch({ args: ['--enable-unsafe-swiftshader', '--use-angle=swiftshader'] });
  try {
    await testPrism(browser);
    await testSite(browser);
  }
  finally { await browser.close(); }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
