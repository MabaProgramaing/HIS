// A *transactional* walk over the Phase 7 screens: the RFID page and the item form's new global
// identifiers. Unlike ui-walk.mjs this does not just load routes — it types, saves, and reads back,
// because "the page rendered" and "the feature works" are different claims and only the second one
// is worth making.
//
// Setup (same as ui-walk.mjs):
//   API          Cors__AllowedOrigins__0=http://localhost:4205 dotnet run --project src/Presentation/GreenLand.API --urls http://localhost:8090
//   dev server   npx nx serve his-inventory --port 4205
import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';

const BASE = 'http://localhost:4205/inventory';
const API = 'http://localhost:8090/api/v1';
const OUT = process.argv[2] || 'C:/Users/Administrator/Documents/coding/HIS/docs/reports/screenshots/2026-09-10-rfid';

// The published GS1 vector is 3074257BF7194E4000001A85 — GTIN 80614141123458, serial 6789.
//
// A tag is never deleted (a retired tag that reappears is information), so re-registering the exact
// vector fails on the second run and the walk stops being repeatable. The serial occupies the last
// 38 bits, so randomising the final 8 hex characters — 32 bits, entirely inside it — gives a fresh
// tag every run while leaving the decoded GTIN identical, which is what the assertions check.
const SERIAL_VECTOR = '3074257BF7194E40';
const EPC = SERIAL_VECTOR + [...crypto.getRandomValues(new Uint8Array(4))]
  .map((b) => b.toString(16).padStart(2, '0')).join('').toUpperCase();

const SSCC_EPC = '3174257BF4499602D2000000';

fs.mkdirSync(OUT, { recursive: true });

const problems = [];
const steps = [];

const browser = await chromium.launch();
const context = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
const page = await context.newPage();

page.on('console', (msg) => {
  if (msg.type() === 'error') problems.push(`console: ${msg.text().slice(0, 300)}`);
});
page.on('pageerror', (err) => problems.push(`pageerror: ${String(err).slice(0, 300)}`));
page.on('response', (res) => {
  if (res.status() >= 400 && res.url().includes('/api/')) {
    problems.push(`http ${res.status()} ${res.url().replace(API, '')}`);
  }
});

async function step(name, fn) {
  const from = problems.length;
  let failure = null;

  try {
    await fn();
  } catch (e) {
    failure = String(e).split('\n')[0].slice(0, 200);
    problems.push(`${name}: ${failure}`);
  }

  await page.waitForTimeout(600);
  await page.screenshot({ path: path.join(OUT, `${name}.png`), fullPage: true });

  const mine = problems.slice(from);
  steps.push({ name, problems: mine });
  console.log(`${mine.length === 0 ? 'OK  ' : 'PROB'} ${name}${mine.length ? '  <- ' + mine.join(' | ') : ''}`);
}

// ---- log in, and clear anything a previous run left ---------------------------------------------
const login = await context.request.post(`${API}/auth/login`, {
  data: { username: 'admin', password: 'admin123' },
});
console.log('login:', login.status());

console.log('epc for this run:', EPC);

await page.goto(`${BASE}/dashboard`, { waitUntil: 'networkidle', timeout: 60000 });
await page.waitForTimeout(2500);
console.log('url after login:', page.url());

problems.length = 0;

// ---- 1. the RFID page loads and is reachable from the nav ---------------------------------------
await step('01-rfid-nav', async () => {
  await page.goto(`${BASE}/rfid`, { waitUntil: 'networkidle', timeout: 45000 });
  await page.waitForTimeout(1200);

  const heading = await page.locator('h1, .inventory-page__title').first().innerText();

  if (!/RFID/i.test(heading)) throw new Error(`unexpected heading: ${heading}`);

  // Nav membership is checked from the RFID page, not the dashboard: the sidebar renders only the
  // active group's links, so asking from elsewhere reports "missing" for every entry in every other
  // group. Clicking the link is not the thing under test — that it is present, and permission-gated
  // to a user who holds inventory:rfid:read, is.
  const links = await page.locator('nav a').evaluateAll((as) => as.map((a) => a.getAttribute('href')));

  if (!links.includes('/inventory/rfid')) {
    throw new Error(`RFID is not in the nav for this user; nav had: ${links.join(' ')}`);
  }
});

// ---- 2. resolve an SGTIN: the EPC decodes to a GTIN and a serial ---------------------------------
await step('02-resolve-sgtin', async () => {
  await page.fill('.rfid__resolve-input input', EPC);
  await page.keyboard.press('Enter');
  await page.waitForTimeout(1500);

  const body = await page.locator('.rfid__result-card').first().innerText();

  // The GTIN is the strong assertion: rebuilding it exercises the partition table, the company
  // prefix/item reference split and the check digit, and it stays constant while the serial varies.
  if (!body.includes('80614141123458')) throw new Error(`GTIN not shown; card read: ${body.slice(0, 200)}`);

  // The serial is randomised per run, so what is checked is that one came back at all.
  const serial = await page.locator('.rfid__facts div', { hasText: 'Serial' }).first().innerText();

  if (!/\d{2,}/.test(serial)) throw new Error(`no serial decoded; cell read: ${serial}`);
});

// ---- 3. resolve an SSCC: a pallet label, and it says so ------------------------------------------
await step('03-resolve-sscc', async () => {
  await page.fill('.rfid__resolve-input input', SSCC_EPC);
  await page.keyboard.press('Enter');
  await page.waitForTimeout(1500);

  const body = await page.locator('.rfid__result-card').first().innerText();

  if (!body.includes('106141412345678908')) throw new Error(`SSCC not shown; card read: ${body.slice(0, 200)}`);
});

// ---- 4. register a tag from the resolve result ---------------------------------------------------
await step('04-register-tag', async () => {
  await page.fill('.rfid__resolve-input input', EPC);
  await page.keyboard.press('Enter');
  await page.waitForTimeout(1500);

  await page.getByRole('button', { name: /Register this tag/i }).click();
  await page.waitForTimeout(800);

  await page.getByRole('button', { name: /^Save$/i }).click();
  await page.waitForTimeout(2000);
});

// ---- 5. the tag appears in the list, decoded --------------------------------------------------- -
await step('05-tag-listed', async () => {
  await page.getByRole('tab', { name: /Tags/i }).click();
  await page.waitForTimeout(1800);

  const table = await page.locator('table').first().innerText();

  if (!table.includes(EPC)) throw new Error(`registered tag missing from the list: ${table.slice(0, 300)}`);
  if (!table.includes('SGTIN-96')) throw new Error('scheme not shown in the list');
});

// ---- 6. reads tab loads ------------------------------------------------------------------------
await step('06-reads-tab', async () => {
  await page.getByRole('tab', { name: /Reads/i }).click();
  await page.waitForTimeout(1800);
});

// ---- 7. the item form rejects a bad GTIN and normalises a good one ------------------------------
await step('07-item-gtin-invalid', async () => {
  await page.goto(`${BASE}/items/new`, { waitUntil: 'networkidle', timeout: 45000 });
  await page.waitForTimeout(1200);

  const gtin = page.locator('input[formcontrolname="gtin"]');
  await gtin.fill('5901234123456'); // last digit wrong
  await gtin.blur();
  await page.waitForTimeout(600);

  const text = await page.locator('.item-form__error').first().innerText();

  if (!/GTIN/i.test(text)) throw new Error(`no check-digit error shown; got: ${text}`);
});

await step('08-item-gtin-normalised', async () => {
  const gtin = page.locator('input[formcontrolname="gtin"]');
  await gtin.fill('5901234123457'); // valid EAN-13
  await gtin.blur();
  await page.waitForTimeout(600);

  const hint = await page.locator('.item-form__hint').first().innerText();

  if (!hint.includes('05901234123457')) throw new Error(`normalised form not shown; got: ${hint}`);
});

// ---- 9. retire the tag, leaving the database as we found it -------------------------------------
await step('09-retire-tag', async () => {
  await page.goto(`${BASE}/rfid`, { waitUntil: 'networkidle', timeout: 45000 });
  await page.getByRole('tab', { name: /Tags/i }).click();
  await page.waitForTimeout(1800);

  // Retire *our* row, not whichever happens to be first — earlier runs leave retired tags behind.
  const row = page.locator('tr', { hasText: EPC }).first();
  await row.getByRole('button', { name: /^Retire$/i }).click();
  await page.waitForTimeout(800);

  // Confirm dialog
  await page.getByRole('button', { name: /^(Retire|Confirm|Yes)$/i }).last().click();
  await page.waitForTimeout(2000);

  const ourRow = await page.locator('tr', { hasText: EPC }).first().innerText();

  if (!/Retired/i.test(ourRow)) throw new Error(`tag not shown as retired: ${ourRow.slice(0, 300)}`);
});

fs.writeFileSync(path.join(OUT, 'results.json'), JSON.stringify({ steps, problems }, null, 2));

console.log('\n--- summary ---');
console.log(`steps: ${steps.length}, clean: ${steps.filter((s) => !s.problems.length).length}`);
console.log(`total problems: ${problems.length}`);

await browser.close();

process.exit(problems.length === 0 ? 0 : 1);
