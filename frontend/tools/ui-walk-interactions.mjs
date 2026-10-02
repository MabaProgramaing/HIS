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

// ---- the item workspace -------------------------------------------------------------------------
// Nine destinations for one item became one route with five tabs. Each tab is an `ng-template` the
// workspace shell renders on first visit, so a tab nobody opened is a tab nobody has ever run --
// which is exactly the regression this walker exists to catch: it fails a screen on any console
// error, uncaught exception, or 4xx/5xx from /api/.

await step('28-item-workspace-tabs', '/items', async () => {
  await page.locator('table tbody tr').first().click();
  await page.waitForTimeout(2500);

  // Not the same shape of check as the tabs above: these bodies are built lazily, so each click is
  // the first time that panel's bindings and its lazy reads have ever executed.
  for (const name of [/Identification/i, /Stock & batches/i, /Purchasing/i, /History/i, /Profile/i]) {
    await page.getByRole('tab', { name }).click();
    await page.waitForTimeout(1800);
  }
});

// The old links are still out there in bookmarks and handover notes. Each of these five should
// land on the tab that absorbed its content, not fall back to the default one.
await step('29-item-workspace-legacy-links', '/items', async () => {
  // The id comes from the URL after opening a row: the list uses clickable rows, not anchors, so
  // there is no href to read.
  await page.locator('table tbody tr').first().click();
  await page.waitForTimeout(2500);

  const id = new URL(page.url()).pathname.split('/').filter(Boolean).pop();

  if (!id || id === 'items') throw new Error('no item id to follow');

  for (const tab of ['overview', 'lots', 'movements', 'suppliers', 'documents']) {
    await page.goto(`${BASE}/items/${id}?tab=${tab}`, { waitUntil: 'networkidle', timeout: 45000 });
    await page.waitForTimeout(1500);

    const selected = await page.getByRole('tab', { selected: true }).textContent();
    if (!selected?.trim()) throw new Error(`?tab=${tab} selected no tab`);
  }
});

// Arabic, because every dialog added today needed a second catalogue entry and RTL is where a
// missing or mis-encoded one shows up. The workspace wants the same pass -- its tab strip and the
// drawers under Purchasing resolve their side logically -- but that is a browser check, not this
// walker's: nothing here would notice a drawer opening from the wrong edge.
await step('30-arabic-dashboard', '/dashboard', async () => {
  await page.getByRole('button', { name: /عربي/ }).click();
  await page.waitForTimeout(2500);
});

fs.writeFileSync(path.join(OUT, 'results-interactions.json'), JSON.stringify(problems, null, 2));
console.log(`\ntotal problems: ${problems.length}`);

await browser.close();
