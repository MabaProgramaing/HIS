import * as fs from 'fs';
import * as path from 'path';

/**
 * Every translation key a template asks for exists in the catalogue (HIS-170).
 *
 * <p>
 * <b>Why this is worth a test.</b> `ngx-translate` renders a missing key <em>as the key</em>. So a typo
 * puts the literal string `common.close` on a button, and <b>nothing objects</b>: the template compiles,
 * lint passes, the production build succeeds, and the catalogue-parity check beside this one is happy
 * because a key that exists in neither file is missing from neither.
 * </p>
 *
 * <p>
 * <b>This is not hypothetical.</b> HIS-167 shipped a dialog whose footer button was bound to
 * `common.close`, which has never existed — eight keys were added to the catalogue in that task and the
 * one nobody had added was the one only the template mentioned. HIS-168 found it by reading the JSON by
 * hand. This is that reading, automated.
 * </p>
 *
 * <p>
 * <b>What it deliberately does not do.</b> Keys built at runtime — `'doses.stages.' + row.stage` — are
 * not resolvable from source, so a prefix followed by an expression is skipped rather than guessed at.
 * Those are covered by the catalogue-parity check and by the page specs that render them. What this
 * catches is the whole-literal case, which is where typos live.
 * </p>
 */
describe('i18n template keys (every key a template asks for exists)', () => {
  const appDir = path.join(__dirname, '..');
  const catalogPath = path.join(__dirname, '../../../public/i18n/en.json');

  type Catalog = { [key: string]: string | Catalog };

  const en: Catalog = JSON.parse(fs.readFileSync(catalogPath, 'utf-8'));

  function has(catalog: Catalog, key: string): boolean {
    const segments = key.split('.');
    let node: string | Catalog | undefined = catalog;

    for (const segment of segments) {
      if (typeof node !== 'object' || node === null || !(segment in node)) {
        return false;
      }

      node = node[segment];
    }

    return typeof node === 'string';
  }

  function sourceFiles(dir: string): string[] {
    return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
      const full = path.join(dir, entry.name);

      if (entry.isDirectory()) {
        return sourceFiles(full);
      }

      // Specs name keys as expectations, not as bindings.
      return entry.name.endsWith('.ts') && !entry.name.endsWith('.spec.ts') ? [full] : [];
    });
  }

  it('finds template files to check', () => {
    expect(sourceFiles(appDir).length).toBeGreaterThan(20);
  });

  it('has a catalogue entry for every whole-literal key bound with the translate pipe', () => {
    // A quoted string immediately followed by `| translate`, which is the whole-literal form. A key
    // assembled by concatenation ends in `+ something` and does not match, by design.
    const pipeKey = /'([A-Za-z][A-Za-z0-9]*(?:\.[A-Za-z][A-Za-z0-9]*)+)'\s*\|\s*translate/g;

    const missing: string[] = [];

    for (const file of sourceFiles(appDir)) {
      const source = fs.readFileSync(file, 'utf-8');

      for (const match of source.matchAll(pipeKey)) {
        const key = match[1];

        if (!has(en, key)) {
          missing.push(`${path.relative(appDir, file)}: ${key}`);
        }
      }
    }

    // The message is the list, because "a key is missing" sends somebody grepping 55 catalogue
    // sections while the test already knows which file and which key.
    expect(missing).toEqual([]);
  });

  it('has a catalogue entry for every whole-literal key passed to translate.instant', () => {
    const instantKey = /\.instant\(\s*'([A-Za-z][A-Za-z0-9]*(?:\.[A-Za-z][A-Za-z0-9]*)+)'/g;

    const missing: string[] = [];

    for (const file of sourceFiles(appDir)) {
      const source = fs.readFileSync(file, 'utf-8');

      for (const match of source.matchAll(instantKey)) {
        const key = match[1];

        if (!has(en, key)) {
          missing.push(`${path.relative(appDir, file)}: ${key}`);
        }
      }
    }

    expect(missing).toEqual([]);
  });
});
