const assert = require('node:assert/strict');
const { once } = require('node:events');
const { copyFileSync, mkdtempSync, readFileSync, rmSync } = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const test = require('node:test');
const { chromium, expect } = require('@playwright/test');

test('卡面文案只在保存时提示超限，修正前保留当前草稿', async t => {
  const { createEditorServer } = await import('../scripts/card-editor/server.mjs');
  const dataDir = mkdtempSync(join(tmpdir(), 'prismfront-editor-'));
  t.after(() => rmSync(dataDir, { recursive: true, force: true }));
  for (const file of ['cards.json', 'descriptions.json', 'presets.json'])
    copyFileSync(join(__dirname, '../data', file), join(dataDir, file));
  const server = createEditorServer({ dataDir });
  server.listen(0, '127.0.0.1');
  await once(server, 'listening');
  t.after(() => server.close());
  const browser = await chromium.launch();
  t.after(() => browser.close());
  const page = await browser.newPage();
  let writes = 0;
  page.on('request', req => { if (req.method() === 'PUT') writes++; });
  await page.goto('http://127.0.0.1:' + server.address().port + '/#PF1_R05');
  const input = page.getByLabel('卡面文案');
  const count = page.locator('#properties h3 span');
  const save = page.locator('#save');
  const text = '字'.repeat(18);

  async function edit(value) {
    await input.fill(value);
    await input.blur();
    await expect(count).toHaveText(value.length + ' / 18');
    await expect(count).not.toHaveClass(/warn/);
    await expect(input).toHaveJSProperty('validationMessage', '');
    await expect(save).toBeEnabled();
  }

  await edit(text + '甲');
  await save.click();
  await expect(input).toBeFocused();
  await expect(count).toHaveClass(/warn/);
  assert.match(await input.evaluate(el => el.validationMessage), /18 字.*1 字/);

  await edit('第一行\n第二行');
  await page.locator('[data-panel=skills]').click();
  await page.keyboard.press('Control+s');
  await expect(input).toBeFocused();
  assert.match(await input.evaluate(el => el.validationMessage), /换行/);

  await edit(text + '甲乙');
  await page.locator('#next').click();
  await page.getByRole('button', { name: '保存并切换' }).click();
  await expect(input).toBeFocused();
  await expect(input).toHaveValue(text + '甲乙');
  await expect(page.locator('#cardId')).toHaveText('PF1_R05');
  assert.equal(writes, 0);

  await edit(text);
  await save.click();
  await expect(page.locator('#status')).toHaveText('已保存', { timeout: 15000 });
  assert.equal(writes, 1);
  assert.equal(JSON.parse(readFileSync(join(dataDir, 'descriptions.json'), 'utf8')).PF1_R05, text);
});
