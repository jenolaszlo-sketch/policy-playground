// Browser smoke suite for PolicySharp.Playground. Runs against a static server (root or
// repository subpath), exercises both engines, guard/error paths, editing/reset, temporal
// trusted runtime, screenshots, and first-load transfer metrics. No application changes or
// test-only guard bypass are required.
// usage: node tools/smoke-playground.js <chromium|firefox> <base-url-with-trailing-slash> <out-dir> [--full-integrity]
const fs = require('fs');
const path = require('path');
const { chromium, firefox } = require(process.env.PLAYWRIGHT_CORE_PATH || 'D:/temp/pw/node_modules/playwright-core');

const browserName = process.argv[2] || 'chromium';
const baseUrl = process.argv[3];
const outDir = process.argv[4];
const fullIntegrity = process.argv.includes('--full-integrity');
if (!baseUrl || !outDir) {
  console.error('usage: node tools/smoke-playground.js <chromium|firefox> <base-url> <out-dir> [--full-integrity]');
  process.exit(2);
}
fs.mkdirSync(outDir, { recursive: true });
const base = baseUrl.endsWith('/') ? baseUrl : baseUrl + '/';
const isLocal = /^https?:\/\/(127\.0\.0\.1|localhost)(:\d+)?\//.test(base);

(async () => {
  const launchOptions = { headless: true };
  if (browserName === 'chromium') {
    const systemChrome = 'C:/Program Files/Google/Chrome/Application/chrome.exe';
    if (process.env.CHROME_PATH || fs.existsSync(systemChrome))
      launchOptions.executablePath = process.env.CHROME_PATH || systemChrome;
    launchOptions.args = ['--no-sandbox'];
  } else if (browserName !== 'firefox') {
    throw new Error(`unsupported browser ${browserName}`);
  }
  const browser = await (browserName === 'chromium' ? chromium : firefox).launch(launchOptions);
  const context = await browser.newContext({ viewport: { width: 1440, height: 1000 } });
  const page = await context.newPage();
  page.setDefaultTimeout(30000);
  page.setDefaultNavigationTimeout(300000);
  const checks = [];
  const logs = [];
  const requests = [];
  const badResponses = [];
  const expectedSpaFallbacks = [];
  const encoding = {};
  let metrics = {};
  const started = Date.now();

  page.on('console', m => {
    const line = `[console.${m.type()}] ${m.text()}`;
    logs.push(line);
  });
  page.on('pageerror', e => logs.push(`[pageerror] ${e.message}\n${e.stack || ''}`));
  page.on('request', r => requests.push(`${r.method()} ${r.url()}`));
  page.on('requestfailed', r => logs.push(`[requestfailed] ${r.url()} ${r.failure()?.errorText}`));
  page.on('response', r => {
    if (r.status() >= 400) {
      // GitHub Pages serves 404.html for SPA deep links (the app still boots and routes).
      // Accept only that expected fallback; missing assets/other HTTP errors still fail.
      const pathname = new URL(r.url()).pathname.replace(/\/+$/, '');
      const spaRoute = /\/(cedar|dogwood|compare|about)$/.test(pathname);
      if (r.status() === 404 && spaRoute) expectedSpaFallbacks.push(`${r.status()} ${r.url()}`);
      else badResponses.push(`${r.status()} ${r.url()}`);
    }
    if (r.url().includes('dotnet.native.') && r.url().endsWith('.wasm'))
      encoding.wasm = r.headers()['content-encoding'] || '<identity>';
  });
  page.on('crash', () => logs.push('[crash] page crashed'));

  async function check(name, body) {
    try {
      const detail = await body();
      checks.push({ name, pass: true, detail: detail ?? null });
      console.log(`PASS ${name}${detail ? ` — ${detail}` : ''}`);
    } catch (error) {
      checks.push({ name, pass: false, error: String(error && error.message || error) });
      console.log(`FAIL ${name} — ${error && error.message || error}`);
    }
  }

  async function screenshot(name) {
    try {
      await page.evaluate(() => window.scrollTo(0, 0));
      await page.waitForTimeout(100);
      await page.screenshot({ path: path.join(outDir, `${name}.png`), fullPage: true });
    }
    catch (error) { logs.push(`[screenshot:${name}] ${error.message}`); }
  }

  await check('home loads both real native engine identities', async () => {
    await page.goto(base + (fullIntegrity ? '?integrity=full' : ''), { waitUntil: 'load' });
    await page.getByRole('heading', { name: 'PolicySharp Playground', exact: true }).waitFor();
    await page.getByText(/Cedar 4\.13\.0 \(language 4\.5\)/).first().waitFor({ timeout: 300000 });
    const text = await page.locator('body').innerText();
    if (!text.includes('dogwood=1.1.2@929f49e7')) throw new Error('Dogwood identity missing');
    if (!text.includes('rust=1.99.1')) throw new Error('Dogwood Rust identity missing');
    if (!text.includes('100% in your browser')) throw new Error('browser-local disclosure missing');
    return text.match(/Cedar 4\.13\.0[^\n]*/)?.[0];
  });

  await check('metadata, favicon and LinkedIn Open Graph image are present', async () => {
    const title = await page.title();
    if (!title.includes('PolicySharp Playground')) throw new Error(title);
    const og = await page.locator('meta[property="og:image"]').getAttribute('content');
    if (!og || !og.endsWith('/policy-playground/og-image.png')) throw new Error(`og:image=${og}`);
    const image = await context.request.get(og.replace('https://jenolaszlo-sketch.github.io/policy-playground/', base));
    if (!image.ok()) throw new Error(`og image HTTP ${image.status()}`);
    const bytes = (await image.body()).length;
    if (bytes < 1000) throw new Error(`og image only ${bytes} bytes`);
    return `${bytes} image bytes; ${title}`;
  });

  await check('first-load resource metrics captured', async () => {
    metrics = await page.evaluate(() => {
      const resources = performance.getEntriesByType('resource').map(e => ({
        name: e.name, transferSize: e.transferSize, encodedBodySize: e.encodedBodySize,
        decodedBodySize: e.decodedBodySize, duration: Math.round(e.duration)
      }));
      return {
        resources,
        totalTransferSize: resources.reduce((n, e) => n + e.transferSize, 0),
        totalEncodedBodySize: resources.reduce((n, e) => n + e.encodedBodySize, 0),
        totalDecodedBodySize: resources.reduce((n, e) => n + e.decodedBodySize, 0),
        navigation: performance.getEntriesByType('navigation').map(e => ({
          domContentLoaded: Math.round(e.domContentLoadedEventEnd), load: Math.round(e.loadEventEnd)
        }))
      };
    });
    const wasmEncoding = encoding.wasm || '<identity>';
    if (isLocal && wasmEncoding !== 'br') throw new Error(`local wasm Content-Encoding=${wasmEncoding}, expected br`);
    const wasm = metrics.resources.find(e => e.name.includes('dotnet.native.') && e.name.endsWith('.wasm'));
    return `wasm encoding=${wasmEncoding}; wasm ${wasm?.encodedBodySize} encoded / ${wasm?.decodedBodySize} decoded bytes; all resources ${metrics.totalTransferSize} transfer bytes`;
  });
  await screenshot(browserName === 'chromium' ? 'home' : `${browserName}-home`);

  await check('Cedar basic example evaluates to clean Allow with raw JSON', async () => {
    await page.goto(base + '#/cedar?example=cedar-basic-allow', { waitUntil: 'load' });
    await page.getByRole('button', { name: /Authorize/ }).waitFor({ timeout: 300000 });
    await page.getByRole('button', { name: /Authorize/ }).click();
    await page.locator('.badge.allow.clean').waitFor();
    const result = await page.locator('.result').filter({ hasText: 'Authorization' }).innerText();
    if (!result.includes('policy0')) throw new Error(result);
    await page.locator('.result').filter({ hasText: 'Authorization' }).locator('summary').click();
    const raw = await page.locator('.result').filter({ hasText: 'Authorization' }).locator('details.raw pre').innerText();
    if (!raw.includes('decision') || !raw.includes('policy0')) throw new Error('raw response missing fields');
  });
  await screenshot(browserName === 'chromium' ? 'cedar-basic-allow' : `${browserName}-cedar-allow`);

  await check('Cedar editors are editable and reset restores the original', async () => {
    const editor = page.locator('textarea').first();
    const original = await editor.inputValue();
    await editor.fill('forbid(principal, action, resource);');
    await page.getByRole('button', { name: /reset example/ }).click();
    const restored = await editor.inputValue();
    if (restored !== original) throw new Error('reset did not restore policy text');
  });

  await check('Allow-with-policy-errors is visually distinct from clean Allow', async () => {
    await page.locator('select').selectOption('cedar-allow-with-errors');
    await page.getByRole('button', { name: /Authorize/ }).click();
    await page.locator('.badge.allow.dirty').waitFor();
    const result = await page.locator('.result').filter({ hasText: 'Authorization' }).innerText();
    if (!result.includes('1 policy error')) throw new Error(result);
  });
  await screenshot(browserName === 'chromium' ? 'cedar-allow-with-errors' : `${browserName}-cedar-errors`);

  await check('Cedar parse errors are structured and contained', async () => {
    await page.locator('textarea').first().fill('not a policy');
    await page.getByRole('button', { name: 'Parse policies', exact: true }).click();
    const result = page.locator('.result').filter({ hasText: 'Policy parsing' });
    await result.locator('.badge.bad').waitFor();
    if (!(await result.innerText()).includes('did not parse')) throw new Error(await result.innerText());
  });

  await check('mandatory guard rejects stack-exhaustion-shaped policy before native call', async () => {
    await page.locator('textarea').first().fill('('.repeat(500));
    await page.getByRole('button', { name: 'Parse policies', exact: true }).click();
    const rejection = page.locator('.guard-reject');
    await rejection.waitFor();
    const text = await rejection.innerText();
    if (!text.includes('before any native call') || !text.includes('depth 65')) throw new Error(text);
  });

  await check('Cedar forbid precedence example determines Deny', async () => {
    await page.locator('select').selectOption('cedar-forbid-precedence');
    await page.getByRole('button', { name: /Authorize/ }).click();
    await page.locator('.badge.deny').waitFor();
    const result = await page.locator('.result').filter({ hasText: 'Authorization' }).innerText();
    if (!result.includes('policy1')) throw new Error(result);
  });

  await check('Dogwood parse, macro expansion, lowering and adapter evaluation work', async () => {
    await page.goto(base + '#/dogwood?example=dogwood-macros', { waitUntil: 'load' });
    await page.getByRole('button', { name: 'Parse', exact: true }).waitFor({ timeout: 300000 });
    await page.getByRole('button', { name: 'Parse', exact: true }).click();
    const parse = page.locator('.result').filter({ hasText: 'Parse (Dogwood)' });
    await parse.locator('.badge.ok').waitFor();
    if (!(await parse.innerText()).includes('1 policy/policies')) throw new Error(await parse.innerText());
    await page.getByRole('button', { name: 'Validate + lower', exact: true }).click();
    const lower = page.locator('.result').filter({ hasText: 'Validate + lower (Dogwood)' });
    await lower.locator('table.rules').waitFor();
    const lowerText = await lower.innerText();
    if (!lowerText.includes('policy_0') || !lowerText.includes('context.count < 100')) throw new Error(lowerText);
    await page.getByRole('button', { name: /Evaluate via adapter/ }).click();
    await page.locator('.badge.allow.clean').waitFor();
    const evaluation = await page.locator('.result').filter({ hasText: 'Adapter evaluation' }).innerText();
    if (!evaluation.includes('self-contained: yes')) throw new Error(evaluation);
  });
  await screenshot(browserName === 'chromium' ? 'dogwood-macros-lowered' : `${browserName}-dogwood`);

  await check('temporal example uses the trusted runtime and allows with trusted history', async () => {
    await page.locator('select').selectOption('dogwood-temporal');
    await page.getByRole('button', { name: /Evaluate via adapter/ }).click();
    await page.locator('.badge.allow.clean').waitFor();
    const evaluation = await page.locator('.result').filter({ hasText: 'Adapter evaluation' }).innerText();
    if (!evaluation.includes('self-contained: no') || !evaluation.includes('trusted runtime used: yes'))
      throw new Error(evaluation);
  });
  await screenshot(browserName === 'chromium' ? 'dogwood-temporal-allow' : `${browserName}-temporal`);

  await check('Compare page shows adapter and direct lowered Cedar agree', async () => {
    await page.goto(base + '#/compare?example=dogwood-lower-evaluate', { waitUntil: 'load' });
    const evaluate = page.getByRole('button', { name: /Evaluate both/ });
    await evaluate.waitFor({ timeout: 300000 });
    await evaluate.click();
    const result = page.locator('.result').filter({ hasText: 'Adapter vs direct Cedar comparison' });
    await result.locator('.badge.ok').waitFor();
    const text = await result.innerText();
    if (!text.includes('AGREE')) throw new Error(text);
    if (!text.includes('permit') && !text.includes('forbid')) throw new Error('lowered Cedar policy text missing');
    if (!text.includes('Lowered Cedar policy text')) throw new Error('lowered policy section missing');
    return text.match(/AGREE[^\n]*/)?.[0];
  });
  await screenshot(browserName === 'chromium' ? 'compare-agree' : `${browserName}-compare`);

  await check('About page discloses integrity mode and demo-only enforcement boundary', async () => {
    await page.goto(base + '#/about' + (fullIntegrity ? '?integrity=full' : ''), { waitUntil: 'load' });
    await page.getByRole('heading', { name: 'About, build identity & integrity' }).waitFor({ timeout: 300000 });
    const text = await page.locator('body').innerText();
    if (!text.includes('not a trusted enforcement boundary')) throw new Error('enforcement disclosure missing');
    if (!text.includes('not comprehensive') && !text.includes('not\ncomprehensive')) {
      // The exact guard wording is wrapped in HTML; accept the shorter documented statement.
      if (!text.includes('DoS protection')) throw new Error('guard limitation missing');
    }
    if (fullIntegrity && !text.includes('full (identity + served WASM SHA-256 re-hashed in browser)'))
      throw new Error('full integrity mode not displayed');
  });

  await check('no uncaught page errors, failed requests or HTTP errors', async () => {
    const fatal = logs.filter(x => x.startsWith('[pageerror]') || x.startsWith('[requestfailed]') || x.startsWith('[crash]'));
    if (fatal.length || badResponses.length) throw new Error([...fatal, ...badResponses].join('\n'));
    if (fullIntegrity) {
      const origin = new URL(base).origin;
      const foreign = requests.filter(r => !r.startsWith(`GET ${base}`) && !r.startsWith(`GET ${origin}/`));
      if (foreign.length) throw new Error(`unexpected requests: ${foreign.join('\n')}`);
    }
    return `${requests.length} requests; ${expectedSpaFallbacks.length} expected SPA-fallback 404(s)`;
  });

  const report = {
    suite: 'policy-playground-browser-smoke', browser: browserName,
    browserVersion: browser.version(), baseUrl: base, fullIntegrity,
    elapsedMs: Date.now() - started, checks, metrics, wasmContentEncoding: encoding.wasm || '<identity>',
    requests, badResponses, expectedSpaFallbacks, logs,
    summary: { passed: checks.filter(c => c.pass).length, failed: checks.filter(c => !c.pass).length }
  };
  fs.writeFileSync(path.join(outDir, `${browserName}${fullIntegrity ? '-full' : ''}-smoke.json`), JSON.stringify(report, null, 2));
  fs.writeFileSync(path.join(outDir, `${browserName}${fullIntegrity ? '-full' : ''}-smoke.txt`),
    checks.map(c => `${c.pass ? 'PASS' : 'FAIL'} ${c.name}${c.error ? ` — ${c.error}` : ''}`).join('\n') +
    `\n=== SUMMARY ${report.summary.passed} passed, ${report.summary.failed} failed ===\n` +
    `=== LOGS ===\n${logs.join('\n')}\n`);
  console.log(`=== ${browserName} SUMMARY: ${report.summary.passed} passed, ${report.summary.failed} failed ===`);
  await browser.close();
  process.exitCode = report.summary.failed === 0 ? 0 : 1;
})().catch(error => {
  console.error('SMOKE RUNNER FAILED', error);
  process.exit(1);
});
