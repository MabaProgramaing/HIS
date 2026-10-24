import * as fs from 'fs';
import * as path from 'path';

/**
 * Every translation key a template asks for exists, and the two catalogues agree on which keys
 * there are.
 *
 * <p>
 * <b>Why this is worth a test.</b> `ngx-translate` renders a missing key <em>as the key</em>. So a
 * typo puts the literal string `common.quantityPlaceholder` inside an input instead of an example,
 * and nothing objects: the template compiles, lint passes, the production build succeeds. There is
 * no stage between writing the key and a user reading it where the mistake surfaces.
 * </p>
 *
 * <p>
 * <b>Why it exists here now.</b> `his-emr` has had this guard for a while; inventory had none, and
 * the placeholder work added roughly a hundred and thirty keys across two catalogues with scripts.
 * That is exactly the shape of change this catches -- a key wired into a template under one
 * spelling and written into the JSON under another, or added to English and forgotten in Arabic.
 * </p>
 *
 * <p>
 * <b>What it deliberately does not do.</b> Keys built at runtime -- `'itemType.' + value` or
 * `` `adjustmentReason.${code}` `` -- are not resolvable from source, so a prefix followed by an
 * expression is skipped rather than guessed at. The parity check below covers whether those keys
 * exist in both files; whether the prefix is right is a job for the page specs that render them.
 * </p>
 */
describe('i18n template keys (every key a template asks for exists)', () => {
  const appDir = path.join(__dirname, '..');
  const i18nDir = path.join(__dirname, '../../../public/i18n');

  type Catalog = { [key: string]: string | Catalog };

  const en: Catalog = JSON.parse(fs.readFileSync(path.join(i18nDir, 'en.json'), 'utf-8'));
  const ar: Catalog = JSON.parse(fs.readFileSync(path.join(i18nDir, 'ar.json'), 'utf-8'));

  function has(catalog: Catalog, key: string): boolean {
    let node: string | Catalog | undefined = catalog;

    for (const segment of key.split('.')) {
      if (typeof node !== 'object' || node === null || !(segment in node)) {
        return false;
      }

      node = node[segment];
    }

    return typeof node === 'string';
  }

  /** Every leaf key, dotted, so two catalogues can be compared as sets rather than by eye. */
  function leaves(catalog: Catalog, prefix = ''): string[] {
    return Object.entries(catalog).flatMap(([key, value]) => {
      const full = prefix ? `${prefix}.${key}` : key;
      return typeof value === 'string' ? [full] : leaves(value, full);
    });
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

  function missingKeys(pattern: RegExp): string[] {
    const missing: string[] = [];

    for (const file of sourceFiles(appDir)) {
      const source = fs.readFileSync(file, 'utf-8');

      for (const match of source.matchAll(pattern)) {
        if (!has(en, match[1])) {
          missing.push(`${path.relative(appDir, file)}: ${match[1]}`);
        }
      }
    }

    return missing;
  }

  it('finds template files to check', () => {
    expect(sourceFiles(appDir).length).toBeGreaterThan(50);
  });

  it('has a catalogue entry for every whole-literal key bound with the translate pipe', () => {
    // A quoted string immediately followed by `| translate`, which is the whole-literal form. A key
    // assembled by concatenation ends in `+ something` and does not match, by design.
    // The message is the list, because "a key is missing" sends somebody grepping the catalogue
    // while the test already knows which file and which key.
    expect(missingKeys(/'([A-Za-z][A-Za-z0-9]*(?:\.[A-Za-z][A-Za-z0-9]*)+)'\s*\|\s*translate/g)).toEqual([]);
  });

  it('has a catalogue entry for every whole-literal key passed to translate.instant', () => {
    expect(missingKeys(/\.instant\(\s*'([A-Za-z][A-Za-z0-9]*(?:\.[A-Za-z][A-Za-z0-9]*)+)'/g)).toEqual([]);
  });

  /**
   * The check the scripted placeholder work most needed: a key added to English and forgotten in
   * Arabic renders as the dotted key for every Arabic-speaking user and for nobody else, which is
   * the kind of defect that reaches production because the people who would notice it are not the
   * people running the app in development.
   */
  it('has the same keys in both catalogues', () => {
    const english = new Set(leaves(en));
    const arabic = new Set(leaves(ar));

    expect({
      missingFromArabic: [...english].filter((key) => !arabic.has(key)).sort(),
      missingFromEnglish: [...arabic].filter((key) => !english.has(key)).sort(),
    }).toEqual({ missingFromArabic: [], missingFromEnglish: [] });
  });
});
