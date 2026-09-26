// Focused check for the required-marker layout fix: shoots the screens with the densest required
// fields, and measures whether the marker actually shares a line with its label text rather than
// only looking as though it might.
import { chromium } from 'playwright';
import fs from 'node:fs';
import path from 'node:path';

const BASE = 'http://localhost:4205/inventory';
const OUT = process.argv[2] || 'C:/Users/Administrator/Documents/coding/HIS/docs/reports/screenshots/2026-09-10';

fs.mkdirSync(OUT, { recursive: true });

const browser = await chromium.launch();
const context = await browser.newContext({ viewport: { width: 1600, height: 1000 } });
const page = await context.newPage();

await context.request.post('http://localhost:8090/api/v1/auth/login', {
  data: { username: 'admin', password: 'admin123' },
});

/**
 * The assertion that matters: for every required marker on screen, is its vertical midpoint within
 * a couple of pixels of the label text's? If the marker wrapped onto its own row it sits a whole
 * line-height below, which no amount of squinting at a screenshot settles reliably.
 */
async function measureMarkers() {
  return page.evaluate(() => {
    const out = [];

    for (const field of document.querySelectorAll('.inventory-field')) {
      const marker = field.querySelector(':scope > span[aria-hidden="true"]');
      if (!marker) continue;

      const range = document.createRange();
      range.setStart(field, 0);
      range.setEnd(field, 0);

      // The label text is the field's first text node.
      const text = [...field.childNodes].find(
        (n) => n.nodeType === Node.TEXT_NODE && n.textContent.trim().length,
      );
      if (!text) continue;

      range.selectNode(text);
      const textBox = range.getBoundingClientRect();
      const markerBox = marker.getBoundingClientRect();

      out.push({
        label: text.textContent.trim().slice(0, 40),
        sameLine: Math.abs((textBox.top + textBox.bottom) / 2 - (markerBox.top + markerBox.bottom) / 2) < 4,
        drop: Math.round(markerBox.top - textBox.top),
      });
    }

    return out;
  });
}

const screens = [
  ['30-picking-preview', '/picking-policies', async () => {
    await page.getByRole('button', { name: /Preview a pick/i }).click();
  }],
  ['31-item-form', '/items/new', async () => {}],
  ['32-requisition-form', '/requisitions/new', async () => {}],
];

let checked = 0;
let wrapped = 0;

for (const [name, route, action] of screens) {
  await page.goto(`${BASE}${route}`, { waitUntil: 'networkidle', timeout: 45000 });
  await page.waitForTimeout(1500);
  await action();
  await page.waitForTimeout(1200);

  const markers = await measureMarkers();
  checked += markers.length;

  const bad = markers.filter((m) => !m.sameLine);
  wrapped += bad.length;

  await page.screenshot({ path: path.join(OUT, `${name}.png`), fullPage: true });

  console.log(`${bad.length ? 'PROB' : 'OK  '} ${name}: ${markers.length} markers, ${bad.length} wrapped`);
  for (const b of bad) console.log(`      "${b.label}" dropped ${b.drop}px`);
}

console.log(`\n${checked} required markers checked, ${wrapped} on their own line`);

await browser.close();
process.exit(wrapped === 0 ? 0 : 1);
