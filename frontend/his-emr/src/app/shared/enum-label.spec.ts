import * as fs from 'fs';
import * as path from 'path';
import { TranslateService } from '@ngx-translate/core';
import { enumLabel } from './enum-label';

/**
 * Raw API enum values ("NotGiven", "InTheatre") render through one vocabulary, `emr.enum.*`. These
 * checks keep it honest: the fallbacks never surface a translation key, and every value a dropdown
 * in the EMR can offer has a label -- so a new enum member cannot quietly show English in Arabic.
 */
describe('enumLabel', () => {
  const catalog: Record<string, string> = { 'emr.enum.NotGiven': 'لم يُعطَ' };
  const translate = { instant: (key: string) => catalog[key] ?? key } as unknown as TranslateService;

  it('uses the catalogue label when there is one', () => {
    expect(enumLabel(translate, 'NotGiven')).toBe('لم يُعطَ');
  });

  it('falls back to humanised English for the badge, and to the raw value when asked', () => {
    expect(enumLabel(translate, 'InTheatre')).toBe('In Theatre');
    expect(enumLabel(translate, 'WHO 2006 reference', (raw) => raw)).toBe('WHO 2006 reference');
  });

  it('renders an empty value as a dash, never as a key', () => {
    expect(enumLabel(translate, null)).toBe('—');
    expect(enumLabel(translate, '')).toBe('—');
  });
});

describe('emr.enum vocabulary covers every exported option list', () => {
  const appDir = path.join(__dirname, '..');
  const catalog = JSON.parse(fs.readFileSync(path.join(__dirname, '../../../public/i18n/en.json'), 'utf-8'));
  const labels: Record<string, string> = catalog.emr.enum;

  function sourceFiles(dir: string): string[] {
    return fs.readdirSync(dir, { withFileTypes: true }).flatMap((entry) => {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) return sourceFiles(full);
      return entry.name.endsWith('.ts') && !entry.name.endsWith('.spec.ts') ? [full] : [];
    });
  }

  it('has a label for every value of every exported *_OPTIONS constant', () => {
    // `export const X_OPTIONS: SomeEnum[] = ['A', 'B']` -- the lists the EMR dropdowns offer.
    const optionList = /export const (\w+_OPTIONS)\s*:\s*\w+\[\]\s*=\s*\[([^\]]*)\]/g;
    const missing: string[] = [];

    for (const file of sourceFiles(appDir)) {
      const source = fs.readFileSync(file, 'utf-8');
      for (const match of source.matchAll(optionList)) {
        for (const value of match[2].matchAll(/'([A-Za-z]+)'/g)) {
          if (!(value[1] in labels)) {
            missing.push(`${path.relative(appDir, file)} ${match[1]}: ${value[1]}`);
          }
        }
      }
    }

    expect(missing).toEqual([]);
  });
});
