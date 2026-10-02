import * as fs from 'fs';
import * as path from 'path';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { provideTranslateService } from '@ngx-translate/core';
import { PharmacyScannerModeService } from '../handheld/scanner-mode.service';
import { PharmacyNavComponent } from './pharmacy-nav.component';

/**
 * The sidebar had 34 of its 56 entries under one heading called Overview, which is a flat list of
 * 34 with a label on top. Regrouping a menu is the kind of change that quietly loses a link -- a
 * route dropped in the move is a page that still exists and can no longer be reached -- so what is
 * pinned here is that every route survived, each in one place, and that the headings are the four
 * intended plus none.
 */
describe('PharmacyNavComponent', () => {
  function items() {
    TestBed.configureTestingModule({
      imports: [PharmacyNavComponent],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        {
          provide: PharmacyScannerModeService,
          useValue: { enabled: () => false, terminator: () => 'both', toggle: () => undefined, setTerminator: () => undefined },
        },
      ],
    });

    const fixture = TestBed.createComponent(PharmacyNavComponent);
    fixture.detectChanges();

    // `items` is protected; bracket access reads it without widening the component's API.
    return (
      fixture.componentInstance as unknown as {
        items: () => { label: string; routerLink: string; group?: string }[];
      }
    )['items']();
  }

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('offers every pharmacy destination exactly once', () => {
    const routes = items().map((item) => item.routerLink);

    expect(routes).toHaveLength(56);
    expect(new Set(routes).size).toBe(56);
  });

  it('files them under four headings', () => {
    // Three sections became four, and the 34-entry Overview is gone.
    const headings = items()
      .map((item) => item.group)
      .filter((group): group is string => !!group);

    expect(headings).toHaveLength(4);
    expect(new Set(headings).size).toBe(4);
  });

  it('keeps the whole-module views above every collapsible section', () => {
    // gl-module-nav renders the items before the first heading above the sections and never closes
    // them. The dashboard is where the module opens; the other two are where you look at all of it.
    const list = items();
    const firstGrouped = list.findIndex((item) => item.group);

    expect(list.slice(0, firstGrouped).map((item) => item.routerLink)).toEqual([
      '/dashboard',
      '/analytics',
      '/reports',
    ]);
  });

  it('opens each section on the entry someone comes to it for', () => {
    const list = items();
    const openers = list.filter((item) => item.group).map((item) => item.routerLink);

    expect(openers).toEqual(['/queue', '/patient-medications', '/shortages', '/medications']);
  });

  it('names only keys both catalogues actually carry', () => {
    // ngx-translate renders a missing key as the key, so a renamed heading nobody added shows the
    // user `navGroup.dispensing`. The i18n-template-keys check beside this one cannot catch it:
    // this nav resolves `instant(entry.key)` from a variable, so its 56 labels and 4 headings are
    // invisible to a scan for `instant('literal')`.
    const source = fs.readFileSync(path.join(__dirname, 'pharmacy-nav.component.ts'), 'utf-8');
    const keys = [...source.matchAll(/(?:groupK|k)ey: '([^']+)'/g)].map((match) => match[1]);

    expect(keys.length).toBe(60); // 56 labels + 4 headings

    const missing: string[] = [];

    for (const lang of ['en', 'ar']) {
      const catalogue = JSON.parse(
        fs.readFileSync(path.join(__dirname, `../../../public/i18n/${lang}.json`), 'utf-8'),
      );

      for (const key of keys) {
        const value = key.split('.').reduce<unknown>((node, segment) => {
          return node && typeof node === 'object' ? (node as Record<string, unknown>)[segment] : undefined;
        }, catalogue);

        if (typeof value !== 'string') missing.push(`${lang}: ${key}`);
      }
    }

    // The message is the list, because "a key is missing" otherwise sends somebody grepping.
    expect(missing).toEqual([]);
  });
});
