// Run against wrangler dev --local. Never use the production password or database.
const assert = require('node:assert/strict');
const { randomUUID } = require('node:crypto');
const { readFileSync } = require('node:fs');
const { chromium, expect } = require('@playwright/test');
const { cards } = require('../data/cards.json');

const port = Number(process.argv[2] || 8787);
const root = 'https://127.0.0.1:' + port;
const password = process.env.ADMIN_PASSWORD;
const note = '自动化测试 ' + randomUUID();
assert.ok(password, '请通过 .dev.vars 设置本地测试用的 ADMIN_PASSWORD。');

async function testEditor(browser) {
  const context = await browser.newContext({ baseURL: root, ignoreHTTPSErrors: true, locale: 'zh-CN' });
  const page = await context.newPage();
  const find = selector => page.locator(selector);
  const errors = [];
  context.on('weberror', error => errors.push(error.error().message));
  await page.goto('/admin');
  await expect(find('#login')).toBeVisible();
  assert.equal(page.url(), root + '/admin');
  await find('#password').fill(password);
  await find('#enter').click();
  await expect(find('#list button')).toHaveCount(Object.keys(cards).length);

  const list = async () => (await (await context.request.get('/admin/api/suggestions')).json()).suggestions;
  const previous = await list();
  const available = Object.values(cards).filter(card => card.data.collectible &&
    !previous.some(item => item.cardId === card.id));
  const [first, second] = available;
  assert.ok(second, '至少需要两张没有保存过建议的测试卡。');
  const save = async current => {
    await current.locator('#save').click();
    await expect(current.locator('#status')).toHaveText('已保存');
  };
  try {
    await find('#query').fill(first.id);
    await find('[aria-label="增加费用"]').click();
    await find('#note').fill(note);
    await save(page);
    await page.reload();
    await expect(find('#note')).toHaveValue(note);
    await find('#compare').click();
    await expect(find('#cost')).toHaveText(String(first.data.cost));
    await find('#compare').click();
    await expect(find('#cost')).toHaveText(String(first.data.cost + 1));

    const other = await context.newPage();
    await other.goto('/admin#' + first.id);
    await expect(other.locator('#note')).toHaveValue(note);
    await other.locator('#note').fill(note + ' 其他标签页');
    await save(other);
    await find('#note').fill('尚未保存的草稿');
    await find('#save').click();
    await find('#resolveConflict').click();
    await expect(find('#versions')).toContainText('其他标签页');
    await expect(find('#versions')).toContainText('尚未保存的草稿');
    await find('#conflict [value=load]').click();
    await expect(find('#note')).toHaveValue(note + ' 其他标签页');

    await find('#query').fill(second.id);
    await find('#note').fill(note + ' 只写说明');
    await save(page);
    await expect(find('#reviewStatus')).toHaveText('待处理');
    await expect(find('#outdated')).toBeHidden();
    // Simulate a new project catalog while the note still points at its original card.
    await other.route('**/admin/api/cards', async route => {
      const response = await route.fetch();
      const json = await response.json();
      json.bundle.cards[second.id].data.cost++;
      await route.fulfill({ response, json });
    });
    await other.locator('#query').fill(second.id);
    await other.reload();
    await other.locator('#catalogDiff').click();
    await expect(other.locator('#diffContent del')).toHaveText(String(second.data.cost));
    await expect(other.locator('#diffContent ins')).toHaveText(String(second.data.cost + 1));
    await other.locator('#diffDialog [data-close]').click();
    await expect(other.locator('#cost')).toHaveText(String(second.data.cost));
    await other.locator('#note').fill(note + ' 未提交的反馈');
    await find('#toggleDone').click();
    await expect(find('#reviewStatus')).toHaveText('已完成');
    await other.locator('#save').click();
    await other.locator('#resolveConflict').click();
    await expect(other.locator('#versions')).toContainText('已完成');
    await expect(other.locator('#versions')).toContainText('未提交的反馈');
    await other.locator('#conflict [value=load]').click();
    await expect(other.locator('#reviewStatus')).toHaveText('已完成');
    await page.reload();
    await expect(find('#reviewStatus')).toHaveText('已完成');
    await expect(find('#toggleDone')).toHaveText('重新打开');
    await find('#note').fill(note + ' 编辑中');
    await expect(find('#toggleDone')).toBeDisabled();
    await expect(find('#noteHint')).toContainText('待处理');
    await find('#note').fill(note + ' 只写说明');
    await find('#toggleDone').click();
    await expect(find('#reviewStatus')).toHaveText('待处理');
    await find('#toggleDone').click();
    await expect(find('#reviewStatus')).toHaveText('已完成');
    await find('#suggestedOnly').click();
    await find('#suggestionFilter [data-status=pending]').click();
    await expect(find('#list [data-id="' + first.id + '"]')).toBeVisible();
    await expect(find('#list [data-id="' + second.id + '"]')).toHaveCount(0);
    await find('#suggestionFilter [data-status=done]').click();
    await expect(find('#list [data-id="' + first.id + '"]')).toHaveCount(0);
    await expect(find('#list [data-id="' + second.id + '"] .saved-mark[data-status=done]')).toBeVisible();
    await find('#query').fill(first.id);
    await find('#clear').click();
    await expect(find('#list button')).toHaveCount(Object.keys(cards).length);
    await page.setViewportSize({ width: 375, height: 667 });
    await find('#export').click();
    await expect(find('#suggestions article')).toHaveCount(previous.length + 2);
    const row = id => find('#suggestions article').filter({ hasText: id });
    await expect(row(first.id).locator('input')).toBeChecked();
    await expect(row(second.id).locator('input')).not.toBeChecked();
    await expect(row(second.id)).toContainText('已完成');
    await find('#checkAll').check();
    await find('#checkAll').uncheck();
    await row(first.id).locator('input').check();
    await row(second.id).locator('input').check();
    for (const format of ['md', 'csv', 'json']) {
      await find('#exportFormat').selectOption(format);
      const download = page.waitForEvent('download');
      await find('#download').click();
      const data = readFileSync(await (await download).path(), 'utf8');
      assert.ok(data.includes('其他标签页') && data.includes('只写说明'));
      if (format === 'json') {
        const { suggestions } = JSON.parse(data);
        assert.equal(suggestions.length, 2);
        const saved = suggestions.find(item => item.cardId === first.id);
        assert.equal(saved.status, 'pending');
        assert.equal(suggestions.find(item => item.cardId === second.id).status, 'done');
        assert.deepEqual(saved.original.card, first);
        assert.equal(saved.proposed.card.data.cost, first.data.cost + 1);
      }
    }
    await find('#exportDialog [data-close]').click();
    for (const id of [second.id, first.id]) {
      await find('#menu').click();
      await find('#query').fill(id);
      await find('#list [data-id="' + id + '"]').click();
      await find('#deleteSuggestion').click();
      await find('#remove [value=remove]').click();
      await expect(find('#status')).toHaveText('原卡');
    }
    assert.deepEqual(await list(), previous);
    assert.deepEqual(errors, []);
  } finally {
    for (const item of await list()) {
      if (!item.note.startsWith(note)) continue;
      await context.request.delete('/admin/api/suggestions/' + item.cardId, {
        headers: { Origin: root }, data: { version: item.version },
      });
    }
  }
  await find('#logout').click();
  await expect(find('.login-page')).toBeVisible();
  assert.equal((await context.request.get('/admin/api/cards')).status(), 401);
}

(async () => {
  const browser = await chromium.launch();
  try {
    await testEditor(browser);
    console.log('ADMIN_TESTS_OK');
  } finally { await browser.close(); }
})().catch(error => {
  console.error(error);
  process.exitCode = 1;
});
