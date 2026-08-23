import { chromium } from 'playwright';

const BASE = 'http://localhost:8080';
const USERNAME = 'e2euser';
const PASSWORD = 'P@ssw0rd123';

function assert(condition, message) {
  if (!condition) {
    throw new Error(`ASSERTION FAILED: ${message}`);
  }
  console.log(`  OK: ${message}`);
}

async function waitForUrlContains(page, fragment, timeoutMs = 8000) {
  await page.waitForFunction((f) => window.location.href.includes(f), fragment, { timeout: timeoutMs });
}

(async () => {
  const browser = await chromium.launch();
  const context = await browser.newContext();

  try {
    console.log('\n[1] Unauthenticated visit to shell root redirects to login');
    const shellPage = await context.newPage();
    await shellPage.goto(`${BASE}/`, { waitUntil: 'networkidle' });
    await waitForUrlContains(shellPage, '/login');
    assert(shellPage.url().includes('/login'), 'redirected to /login when not authenticated');

    console.log('\n[2] Log in from his-shell');
    await shellPage.fill('#gl-input-0', USERNAME);
    await shellPage.fill('#gl-input-1', PASSWORD);
    await shellPage.click('button:has-text("Sign in")');
    await waitForUrlContains(shellPage, 'localhost:8080/');
    await shellPage.waitForSelector('.launcher-tile', { timeout: 8000 });
    const tileCodes = await shellPage.$$eval('.launcher-tile__code', (els) => els.map((e) => e.textContent?.trim()));
    assert(tileCodes.includes('EMR'), `launcher shows EMR tile (got: ${tileCodes.join(',')})`);
    assert(tileCodes.includes('BILLING'), `launcher shows BILLING tile (got: ${tileCodes.join(',')})`);

    console.log('\n[3] Open his-emr directly in a NEW tab (no login) -- silent re-auth via shared cookie');
    const emrPage = await context.newPage();
    await emrPage.goto(`${BASE}/emr`, { waitUntil: 'networkidle' });
    await emrPage.waitForSelector('.gl-shell__header', { timeout: 8000 });
    assert(!emrPage.url().includes('/login'), 'his-emr did NOT redirect to login (silent refresh worked)');
    const emrHeading = await emrPage.textContent('h1');
    assert(emrHeading?.includes('Electronic Medical Records'), 'his-emr home page rendered');

    console.log('\n[4] Reload his-emr -- session persists across a hard reload');
    await emrPage.reload({ waitUntil: 'networkidle' });
    await emrPage.waitForSelector('.gl-shell__header', { timeout: 8000 });
    assert(!emrPage.url().includes('/login'), 'his-emr still authenticated after reload');

    console.log('\n[5] Open his-billing in ANOTHER tab directly (simulates pre-existing open tab)');
    const billingPage = await context.newPage();
    await billingPage.goto(`${BASE}/billing`, { waitUntil: 'networkidle' });
    await billingPage.waitForSelector('.gl-shell__header', { timeout: 8000 });
    assert(!billingPage.url().includes('/login'), 'his-billing authenticated without a second login');

    console.log('\n[6] Log out from his-emr');
    await emrPage.click('button:has-text("Log out")');
    await waitForUrlContains(emrPage, '/login');
    assert(emrPage.url().includes('/login'), 'his-emr redirected to login after logout');

    console.log('\n[7] his-billing (untouched, other tab) auto-logs-out via cross-tab broadcast');
    await waitForUrlContains(billingPage, '/login', 8000);
    assert(billingPage.url().includes('/login'), 'his-billing was redirected to login WITHOUT direct interaction');

    console.log('\n[8] Post-logout: refresh endpoint genuinely rejects the old session (not just client-side)');
    const refreshCheck = await context.request.post(`${BASE}/api/v1/auth/refresh`, { failOnStatusCode: false });
    assert(refreshCheck.status() === 401, `refresh after logout returns 401 (got ${refreshCheck.status()})`);

    console.log('\nALL SSO E2E CHECKS PASSED');
    process.exitCode = 0;
  } catch (err) {
    console.error('\nE2E FAILURE:', err.message);
    process.exitCode = 1;
  } finally {
    await browser.close();
  }
})();
