// Walks every top-level inventory screen, screenshots each, and fails a screen if the browser
// reported a console error, an uncaught exception, or a 4xx/5xx from the API. A screenshot alone
// only proves something was painted; the listeners are what make it evidence.
//
// Setup used to produce docs/reports/screenshots/:
//
//   API          ASPNETCORE_URLS=http://localhost:8090 dotnet run --project src/Presentation/GreenLand.API
//   dev server   npx nx serve his-inventory          (port 4205)
//
// That is deliberately NOT the faithful local topology: tools/dev-proxy.mjs is, putting every module
// app and the API behind one origin the way Nginx does in production, which is what cookie- and
// BroadcastChannel-based SSO actually needs. Two separate ports work here only because cookies
// ignore ports, so the refresh cookie set for localhost reaches :8090 from a page on :4205, and
// because Cors__AllowedOrigins__0 was set to http://localhost:4205. For anything touching the SSO
// loop itself, run behind dev-proxy and see tools/sso-e2e.mjs instead.
import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';

const BASE = 'http://localhost:4205/inventory';
const OUT = process.argv[2] || 'C:/Users/Administrator/Documents/coding/HIS/docs/reports/screenshots/2026-09-07';

fs.mkdirSync(OUT, { recursive: true });

// Anything the page logs that indicates something is actually wrong. A screen that renders but
// throws is exactly what a screenshot alone would not tell you.
const problems = [];

const browser = await chromium.launch();
const context = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
const page = await context.newPage();

page.on('console', (msg) => {
  if (msg.type() === 'error') problems.push(`console: ${msg.text().slice(0, 300)}`);
});
page.on('pageerror', (err) => problems.push(`pageerror: ${String(err).slice(0, 300)}`));
page.on('response', (res) => {
  if (res.status() >= 400 && res.url().includes('/api/')) {
    problems.push(`http ${res.status()} ${res.url().replace('http://localhost:8090/api/v1', '')}`);
  }
});

async function shot(name) {
  await page.waitForTimeout(1200);
  await page.screenshot({ path: path.join(OUT, `${name}.png`), fullPage: true });
  const before = problems.length;
  return before;
}

const results = [];

async function visit(name, route) {
  const from = problems.length;
  await page.goto(`${BASE}${route}`, { waitUntil: 'networkidle', timeout: 45000 }).catch((e) => {
    problems.push(`goto ${route}: ${String(e).slice(0, 200)}`);
  });
  await shot(name);
  const mine = problems.slice(from);
  results.push({ name, route, problems: mine });
  console.log(`${mine.length === 0 ? 'OK  ' : 'PROB'} ${route}${mine.length ? '  <- ' + mine.join(' | ') : ''}`);
}

// ---- log in -------------------------------------------------------------------------------------
//
// There is no login screen in this app: the access token lives in memory and the session is restored
// from a refresh cookie the API sets, with the shell owning the actual sign-in page. So the login
// call is made from inside the page, which puts the cookie in the browser exactly as the shell would.
// Cookies ignore ports, so a cookie for localhost reaches :8090 from a page served on :4205.
// context.request shares the browser context's cookie jar, so the refresh cookie the API sets here
// is the same one the page will send on /auth/refresh.
const login = await context.request.post('http://localhost:8090/api/v1/auth/login', {
  data: { username: 'admin', password: 'admin123' },
});

console.log('login:', login.status());

if (!login.ok()) {
  console.log('login body:', (await login.text()).slice(0, 300));
}

console.log('cookies:', (await context.cookies()).map((c) => `${c.name}@${c.domain}`).join(', ') || 'none');

await page.goto(`${BASE}/dashboard`, { waitUntil: 'networkidle', timeout: 60000 });
await page.waitForTimeout(3000);
await page.screenshot({ path: path.join(OUT, '02-after-login.png'), fullPage: true });
console.log('url after login:', page.url());

// Everything above was setup; only failures from here are the module's.
problems.length = 0;

// ---- the walk -----------------------------------------------------------------------------------
const routes = [
  ['03-dashboard', '/dashboard'],
  ['04-items', '/items'],
  ['05-requisitions', '/requisitions'],
  ['06-purchase-orders', '/purchase-orders'],
  ['07-quality-inspections', '/quality-inspections'],
  ['08-replenishment', '/replenishment'],
  ['09-procedure-templates', '/procedure-templates'],
  ['10-picking-policies', '/picking-policies'],
  ['11-warehouses', '/warehouses'],
  ['12-returns', '/returns'],
  ['13-analytics', '/analytics'],
  ['14-classification', '/classification'],
  ['15-supplier-scorecards', '/supplier-scorecards'],
  ['16-not-found', '/this-route-does-not-exist'],
];

for (const [name, route] of routes) {
  await visit(name, route);
}

fs.writeFileSync(path.join(OUT, 'results.json'), JSON.stringify({ results, problems }, null, 2));

console.log('\n--- summary ---');
console.log(`screens: ${results.length}, clean: ${results.filter((r) => !r.problems.length).length}`);
console.log(`total problems: ${problems.length}`);

await browser.close();
