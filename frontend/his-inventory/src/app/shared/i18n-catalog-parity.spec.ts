import * as fs from 'fs';
import * as path from 'path';

/**
 * Every string extracted into `en.json` (Phase 39) must have a real, non-empty Arabic
 * translation in `ar.json` (Phase 40) -- not a missing key, not an empty string, and not
 * the English text copied verbatim (which would mean a key was missed during translation).
 * 708 keys is too many to verify by eyeballing the file, hence this automated parity check.
 */

type Catalog = { [key: string]: string | Catalog };

function flatten(catalog: Catalog, prefix = ''): Record<string, string> {
  return Object.entries(catalog).reduce<Record<string, string>>((out, [key, value]) => {
    const fullKey = prefix ? `${prefix}.${key}` : key;
    if (typeof value === 'string') {
      out[fullKey] = value;
    } else {
      Object.assign(out, flatten(value, fullKey));
    }
    return out;
  }, {});
}

/**
 * Keys whose Arabic value is legitimately identical to the English. These are identifiers defined by
 * international standards bodies -- GS1 barcode symbologies, and the ABC/VED inventory
 * classifications -- which are written the same way in Arabic technical usage. "Translating" them
 * would make the UI harder to read, not easier, so the parity check has to know they are deliberate.
 *
 * Keep this list short and specific. It exists for genuine standards, not as an escape hatch for
 * keys somebody has not got round to translating.
 */
const IDENTICAL_BY_DESIGN = new Set([
  'classification.abc',
  'classification.ved',
  'barcodes.gtin',
  'barcodes.typeValue.Ean13',
  'barcodes.typeValue.Upc',
  'barcodes.typeValue.Gs1',
  'barcodes.symbologyValue.Ean13',
  'barcodes.symbologyValue.Code128',
  'barcodes.symbologyValue.Gs1DataMatrix',
  // UDI issuing agencies are the accreditors' own names, written in Latin script worldwide --
  // transliterating HIBCC into Arabic would make the value harder to match against the label.
  'items.udiAgency.Gs1',
  'items.udiAgency.Hibcc',
  'items.udiAgency.Iccbba',
  'items.udiAgency.Ifa',
]);

describe('i18n catalog parity (en.json vs ar.json)', () => {
  const i18nDir = path.join(__dirname, '../../../public/i18n');
  const en: Catalog = JSON.parse(fs.readFileSync(path.join(i18nDir, 'en.json'), 'utf-8'));
  const ar: Catalog = JSON.parse(fs.readFileSync(path.join(i18nDir, 'ar.json'), 'utf-8'));
  const flatEn = flatten(en);
  const flatAr = flatten(ar);

  it('has at least one translation key extracted', () => {
    expect(Object.keys(flatEn).length).toBeGreaterThan(0);
  });

  it('has an Arabic entry for every English key, and no extra Arabic-only keys', () => {
    const missingInAr = Object.keys(flatEn).filter((key) => !(key in flatAr));
    const extraInAr = Object.keys(flatAr).filter((key) => !(key in flatEn));

    expect(missingInAr).toEqual([]);
    expect(extraInAr).toEqual([]);
  });

  it('has a non-empty Arabic value for every key', () => {
    const empty = Object.keys(flatEn).filter((key) => !flatAr[key] || flatAr[key].trim() === '');

    expect(empty).toEqual([]);
  });

  it('does not leave any English placeholder text untranslated in ar.json', () => {
    const stillEnglish = Object.keys(flatEn).filter((key) => {
      const enValue = flatEn[key];
      const arValue = flatAr[key];
      // A key is "still English" if the Arabic value is byte-identical to the English value
      // and contains at least one run of Latin letters (i.e. it isn't just shared punctuation,
      // an interpolation token, or a digit).
      if (IDENTICAL_BY_DESIGN.has(key)) {
        return false;
      }

      return arValue === enValue && /[a-zA-Z]{3,}/.test(enValue);
    });

    expect(stillEnglish).toEqual([]);
  });

  it('preserves every interpolation token from en.json in the matching ar.json value', () => {
    const tokenPattern = /\{\{\s*[\w.]+\s*\}\}/g;
    const mismatched: string[] = [];

    for (const key of Object.keys(flatEn)) {
      const enTokens = (flatEn[key].match(tokenPattern) ?? []).sort();
      const arTokens = ((flatAr[key] ?? '').match(tokenPattern) ?? []).sort();
      if (JSON.stringify(enTokens) !== JSON.stringify(arTokens)) {
        mismatched.push(key);
      }
    }

    expect(mismatched).toEqual([]);
  });
});
