// The companion to ui-walk.mjs: that one proves the screens load, this one drives the controls --
// the tabs, drawers and detail pages added on 2026-09-06, which a page load alone never reaches.
// Same setup and the same caveat about dev-proxy; see ui-walk.mjs.
import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';

const BASE = 'http://localhost:4205/inventory';
const OUT = 'C:/Users/Administrator/Documents/coding/HIS/docs/reports/screenshots/2026-09-07';

fs.mkdirSync(OUT, { recursive: true });

const problems = [];
const browser = await chromium.launch();
const context = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
const page = await context.newPage();

page.on('console', (m) => m.type() === 'error' && problems.push(`console: ${m.text().slice(0, 200)}`));
page.on('pageerror', (e) => problems.push(`pageerror: ${String(e).slice(0, 200)}`));
page.on('response', (r) => {
  if (r.status() >= 400 && r.url().includes('/api/')) {
    problems.push(`http ${r.status()} ${r.url().replace('http://localhost:8090/api/v1', '')}`);
  }
});

await context.request.post('http://localhost:8090/api/v1/auth/login', {
  data: { username: 'admin', password: 'admin123' },
});

async function step(name, route, action) {
  const from = problems.length;
  await page.goto(`${BASE}${route}`, { waitUntil: 'networkidle', timeout: 45000 });
  await page.waitForTimeout(1500);

  try {
    await action();
  } catch (e) {
    problems.push(`${name}: ${String(e).split('\n')[0].slice(0, 200)}`);
  }

  await page.waitForTimeout(1200);
  await page.screenshot({ path: path.join(OUT, `${name}.png`), fullPage: true });

  const mine = problems.slice(from);
  console.log(`${mine.length ? 'PROB' : 'OK  '} ${name}${mine.length ? '  <- ' + mine.join(' | ') : ''}`);
}

// ---- the things built today ---------------------------------------------------------------------

await step('20-inspection-register', '/quality-inspections', async () => {
  await page.getByRole('tab', { name: /Recorded inspections/i }).click();
});

await step('21-logical-kits', '/procedure-templates', async () => {
  await page.getByRole('tab', { name: /Logical kits/i }).click();
});

await step('22-picking-preview', '/picking-policies', async () => {
  await page.getByRole('button', { name: /Preview a pick/i }).click();
});

await step('23-putaway-drawer', '/warehouses', async () => {
  // The locations card, and so the putaway control, only exists once a warehouse is selected.
  await page.locator('table tbody tr').first().click();
  await page.waitForTimeout(2000);
  await page.getByRole('button', { name: /Where to put away/i }).first().click();
});

await step('24-replenishment-suggestions', '/replenishment', async () => {
  await page.getByRole('tab', { name: /Suggestions/i }).click();
});

await step('25-purchase-order-detail', '/purchase-orders', async () => {
  await page.locator('table tbody tr').first().click();
  await page.waitForTimeout(2500);
});

await step('26-requisition-detail', '/requisitions', async () => {
  await page.locator('table tbody tr').first().click();
  await page.waitForTimeout(2500);
});

// Arabic, because every dialog added today needed a second catalogue entry and RTL is where a
// missing or mis-encoded one shows up.
await step('27-arabic-dashboard', '/dashboard', async () => {
  await page.getByRole('button', { name: /عربي/ }).click();
  await page.waitForTimeout(2500);
});

fs.writeFileSync(path.join(OUT, 'results-interactions.json'), JSON.stringify(problems, null, 2));
console.log(`\ntotal problems: ${problems.length}`);

await browser.close();
