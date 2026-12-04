'use strict';
// Runs against an isolated agent whose test CA has been trusted in the current user store.
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');
const https = require('https');
const crypto = require('crypto');

async function main() {
  const [base, admin, output, chrome] = process.argv.slice(2);
  const start = async () => {
    const r = await fetch(admin + '/api/legacy/pair/start', { method: 'POST', headers: { 'X-PhoneBox-Legacy-Admin': '1' } });
    if (!r.ok) throw new Error('Cannot create pairing code');
    return (await r.json()).code;
  };
  const browser = await chromium.launch({ executablePath: chrome, headless: true });
  try {
    const context = await browser.newContext({ viewport: { width: 1024, height: 768 }, deviceScaleFactor: 2 });
    const page = await context.newPage();
    const masked = [page.locator('#machine'), page.locator('#system'), page.locator('#cpu-model'), page.locator('#gpu-name')];
    if (process.env.PHONEBOX_BROWSER_CA_FILE) {
      const ca = new crypto.X509Certificate(fs.readFileSync(process.env.PHONEBOX_BROWSER_CA_FILE)).toString();
      // Test-only route proxy: Node validates the isolated CA and hostname; browser TLS itself is not exercised.
      await page.route('**/*', async route => {
        const request = route.request(), url = new URL(request.url());
        if (url.origin !== base) { await route.abort(); return; }
        const headers = request.headers(), data = request.postDataBuffer();
        delete headers.host;
        if (data) headers['content-length'] = String(data.length);
        try {
          const reply = await new Promise((resolve, reject) => {
            const upstream = https.request(url, { method: request.method(), headers, ca }, res => {
              const chunks = []; res.on('data', chunk => chunks.push(chunk));
              res.on('end', () => resolve({ status: res.statusCode, headers: res.headers, body: Buffer.concat(chunks) }));
            });
            upstream.on('error', reject); if (data) upstream.write(data); upstream.end();
          });
          const clean = {};
          for (const key of Object.keys(reply.headers)) if (reply.headers[key] != null) clean[key] = Array.isArray(reply.headers[key]) ? reply.headers[key].join('\n') : String(reply.headers[key]);
          await route.fulfill({ status: reply.status, headers: clean, body: reply.body });
        } catch (error) { await route.abort(); throw error; }
      });
    }
    const errors = [];
    let inFlight = 0, peak = 0, polls = 0;
    page.on('request', req => { if (new URL(req.url()).pathname === '/legacy/api/v1/state') { inFlight++; polls++; peak = Math.max(peak, inFlight); } });
    const finished = req => { if (new URL(req.url()).pathname === '/legacy/api/v1/state') inFlight--; };
    page.on('requestfinished', finished); page.on('requestfailed', finished);
    fs.mkdirSync(output, { recursive: true });
    page.on('pageerror', error => errors.push(error.message));
    await page.goto(base + '/legacy/', { waitUntil: 'load' });
    await page.locator('#pair').waitFor({ state: 'visible' });
    if (await page.evaluate(() => document.documentElement.scrollWidth > innerWidth)) throw new Error('Pairing horizontal overflow');
    const touch = await page.locator('#pair button').boundingBox();
    if (!touch || touch.width < 44 || touch.height < 44) throw new Error('Pair button is too small');
    await page.screenshot({ path: path.join(output, 'legacy-pair.png') });
    const code = await start();
    await page.locator('#code').fill('incorrect');
    await page.locator('#pair button').click();
    await page.getByText('Pairing failed.', { exact: false }).waitFor();
    await page.locator('#code').fill('');
    await page.screenshot({ path: path.join(output, 'legacy-pair-error.png') });
    await page.locator('#code').fill(code);
    await page.locator('#pair button').click();
    await page.locator('#dashboard').waitFor({ state: 'visible' });
    await page.waitForFunction(() => document.querySelector('#memory').textContent.indexOf('GiB') >= 0);
    const domBefore = await page.locator('*').count();
    const heapBefore = await page.evaluate(() => performance.memory ? performance.memory.usedJSHeapSize : null);
    await page.waitForTimeout(Number(process.env.LEGACY_SOAK_SECONDS || 60) * 1000);
    const domAfter = await page.locator('*').count();
    const heapAfter = await page.evaluate(() => performance.memory ? performance.memory.usedJSHeapSize : null);
    if (domBefore !== domAfter || peak > 1) throw new Error('DOM or polling concurrency changed unexpectedly');
    process.stdout.write('Soak: polls=' + polls + ', peak=' + peak + ', DOM=' + domBefore + ' to ' + domAfter + ', JS heap=' + heapBefore + ' to ' + heapAfter + ' bytes\n');
    const before = await page.locator('#updated').textContent();
    await page.waitForFunction(old => document.querySelector('#updated').textContent !== old, before, { timeout: 12000 });
    await page.reload();
    await page.locator('#dashboard').waitFor({ state: 'visible' });
    await page.locator('[data-view="system"]').click();
    if (await page.locator('#page-title').textContent() !== 'System monitor') throw new Error('System navigation failed');
    if (await page.locator('[data-widget="health"]').isVisible()) throw new Error('System view has an unexpected widget');
    await page.locator('[data-widget="gpu"]').waitFor({ state: 'visible' });
    await page.locator('[data-widget="network"]').waitFor({ state: 'visible' });
    await page.screenshot({ path: path.join(output, 'legacy-system.png'), mask: masked, maskColor: '#111d2e', fullPage: true });
    const aiResponse = page.waitForResponse(response => response.url().includes('/legacy/api/v1/state?includeAi=1') && response.status() === 200);
    await page.locator('[data-view="ai"]').click();
    await aiResponse;
    await page.waitForFunction(() => /^\d+$/.test(document.querySelector('#codex-count').textContent), null, { timeout: 12000 });
    await page.screenshot({ path: path.join(output, 'legacy-ai.png'), mask: masked, maskColor: '#111d2e' });
    await page.locator('[data-view="widgets"]').click();
    await page.screenshot({ path: path.join(output, 'legacy-widgets.png'), fullPage: true });
    await page.locator('[data-widget-option="health"]').uncheck();
    await page.locator('[data-view="overview"]').click();
    if (await page.locator('[data-widget="health"]').isVisible()) throw new Error('Widget preference not applied');
    await page.reload();
    await page.locator('#dashboard').waitFor({ state: 'visible' });
    if (await page.locator('[data-widget="health"]').isVisible()) throw new Error('Widget preference not persisted');
    await page.locator('[data-view="widgets"]').click();
    await page.locator('[data-widget-option="health"]').check();
    await page.locator('[data-view="overview"]').click();
    await page.locator('#theme').click();
    if (!await page.locator('body').evaluate(el => el.classList.contains('light'))) throw new Error('Light theme did not activate');
    await page.screenshot({ path: path.join(output, 'legacy-light.png'), mask: masked, maskColor: '#ffffff' });
    await page.reload();
    await page.locator('#dashboard').waitFor({ state: 'visible' });
    if (!await page.locator('body').evaluate(el => el.classList.contains('light'))) throw new Error('Theme preference did not persist');
    await page.locator('#theme').click();
    if (await page.evaluate(() => document.documentElement.scrollWidth > innerWidth)) throw new Error('Landscape horizontal overflow');
    await page.screenshot({ path: path.join(output, 'legacy-landscape.png'), mask: masked, maskColor: '#111d2e' });
    await page.setViewportSize({ width: 768, height: 1024 });
    if (await page.evaluate(() => document.documentElement.scrollWidth > innerWidth)) throw new Error('Portrait horizontal overflow');
    await page.screenshot({ path: path.join(output, 'legacy-portrait.png'), mask: masked, maskColor: '#111d2e' });
    const offline = route => route.abort();
    await page.route('**/legacy/api/v1/state', offline);
    await page.getByText('Connection lost.', { exact: false }).waitFor({ timeout: 12000 });
    await page.screenshot({ path: path.join(output, 'legacy-offline.png'), mask: masked, maskColor: '#111d2e' });
    await page.unroute('**/legacy/api/v1/state', offline);
    await page.waitForFunction(() => document.querySelector('#status').textContent === 'Connected', null, { timeout: 35000 });
    const revoked = await fetch(admin + '/api/legacy/sessions/revoke', { method: 'POST', headers: { 'X-PhoneBox-Legacy-Admin': '1' } });
    if (!revoked.ok) throw new Error('Administrative revoke failed');
    await page.locator('#pair').waitFor({ state: 'visible', timeout: 12000 });
    await page.locator('#code').fill(await start());
    await page.locator('#pair button').click();
    await page.locator('#dashboard').waitFor({ state: 'visible' });
    await page.locator('#logout').click();
    await page.locator('#pair').waitFor({ state: 'visible', timeout: 12000 });
    if (errors.length) throw new Error('JavaScript errors: ' + errors.join('; '));
    await context.close();
    process.stdout.write('PASS: Chromium pairing, real metrics, polling, reload, outage, recovery and revocation\n');
  } finally { await browser.close(); }
}
main().catch(error => { process.stderr.write(error.stack + '\n'); process.exitCode = 1; });
