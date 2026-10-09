import * as fs from 'fs';
import * as path from 'path';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { PharmacyScannerModeService } from '../handheld/scanner-mode.service';
import { PharmacyNavComponent } from './pharmacy-nav.component';
import { PHARMACY_NAV_ROWS, PharmacyNavEntry, isFamily } from './pharmacy-nav.data';

/**
 * The sidebar was 56 rows under four headings, and before that 34 of them under one heading called
 * Overview. It is now 13 rows, eleven of them families.
 *
 * Two things are worth pinning. Regrouping a menu quietly loses links -- a route dropped in the
 * move is a page that still exists and can no longer be reached -- so every destination is counted.
 * And this sidebar filters by permission for the first time, which is the change that can lock
 * someone out, so the filtering is exercised from both ends: a caller who holds one grant, and a
 * caller who holds none.
 */
describe('PharmacyNavComponent', () => {
  interface RenderedItem {
    label: string;
    routerLink: string;
    tabs?: readonly { label: string; routerLink: string }[];
  }

  function itemsFor(hasPermission: (code: string) => boolean): RenderedItem[] {
    TestBed.configureTestingModule({
      imports: [PharmacyNavComponent],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PermissionService, useValue: { hasPermission } },
        {
          provide: PharmacyScannerModeService,
          useValue: { enabled: () => false, terminator: () => 'both', toggle: () => undefined, setTerminator: () => undefined },
        },
      ],
    });

    const fixture = TestBed.createComponent(PharmacyNavComponent);
    fixture.detectChanges();

    // `items` is protected; bracket access reads it without widening the component's API.
    return (fixture.componentInstance as unknown as { items: () => RenderedItem[] })['items']();
  }

  const everything = () => itemsFor(() => true);

  const allEntries: PharmacyNavEntry[] = PHARMACY_NAV_ROWS.flatMap((row) =>
    isFamily(row) ? row.tabs : [row],
  );

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('offers every pharmacy destination exactly once', () => {
    const pages = everything().flatMap((item) => item.tabs?.map((tab) => tab.routerLink) ?? [item.routerLink]);

    // 56 rows became 57 destinations: the queue board and the dispense/issue reconciliation report
    // had no sidebar entry at all, and are adopted here. Nothing was dropped.
    expect(pages).toHaveLength(57);
    expect(new Set(pages).size).toBe(57);
  });

  it('shows thirteen rows, eleven of them families', () => {
    const rows = everything();

    expect(rows).toHaveLength(13);
    expect(rows.filter((row) => row.tabs).length).toBe(11);
  });

  it('keeps the dashboard first and the handheld hub last, neither with tabs', () => {
    // The dashboard is where the module opens; the handheld hub is a scan-first screen for a small
    // device, where a tab bar would be furniture.
    const rows = everything();

    expect(rows[0].routerLink).toBe('/dashboard');
    expect(rows[0].tabs).toBeUndefined();
    expect(rows[rows.length - 1].routerLink).toBe('/handheld');
    expect(rows[rows.length - 1].tabs).toBeUndefined();
  });

  it('opens each family on the page someone comes to it for', () => {
    const openers = everything()
      .filter((row) => row.tabs)
      .map((row) => row.routerLink);

    expect(openers).toEqual([
      '/queue',
      '/outpatient',
      '/compounding',
      '/patient-medications',
      '/controlled',
      '/shortages',
      '/floor-stock',
      '/medications',
      '/settings/dispensing',
      '/settings/high-alert',
      '/analytics',
    ]);
  });

  it('still shows the module-wide rows to a caller who holds no pharmacy grant at all', () => {
    // There is no pharmacy:dashboard:read in the catalogue, and the module root redirects to the
    // dashboard -- so gating it would meet a technician with /access-denied on arrival.
    const rows = itemsFor(() => false);

    expect(rows.map((row) => row.routerLink)).toEqual(['/dashboard', '/reports', '/handheld']);
  });

  it('drops a family whose every tab the caller may not open', () => {
    const rows = itemsFor((code) => code === 'pharmacy:controlled:read');

    expect(rows.find((row) => row.routerLink === '/controlled')?.tabs?.map((t) => t.routerLink)).toEqual([
      '/controlled',
      '/controlled/custody',
      '/controlled/statement',
    ]);
    // Destruction needs its own code, so the family keeps three of its five tabs.
    expect(rows.some((row) => row.routerLink === '/shortages')).toBe(false);
  });

  it('points a family row at the first tab that survived filtering', () => {
    // Only the last tab of Safety & governance is granted; the row must open it rather than the
    // high-alert page the caller cannot see.
    const rows = itemsFor((code) => code === 'pharmacy:break-glass:review');
    const family = rows.find((row) => row.tabs?.length === 1);

    expect(family?.routerLink).toBe('/settings/governance');
  });

  it('gives every row a unique link, because the link is the menu track key', () => {
    const links = everything().map((row) => row.routerLink);

    expect(new Set(links).size).toBe(links.length);
  });

  it('asks only for permission codes the backend actually defines', () => {
    // The hub page this replaces gated a card on `pharmacy:labels:govern`, which exists nowhere in
    // the backend -- so no role could hold it and the card was invisible to everyone. A nav code
    // that no handler declares is the same bug waiting to happen, so it is checked rather than
    // trusted.
    const seeder = fs.readFileSync(
      path.join(
        __dirname,
        '../../../../../backend/src/Infrastructure/GreenLand.Persistence/Seed/IdentitySeeder.cs',
      ),
      'utf-8',
    );

    const unknown = allEntries
      .map((entry) => entry.permission)
      .filter((code): code is string => code !== null)
      .filter((code) => !seeder.includes(`"${code}"`));

    expect(unknown).toEqual([]);
  });

  it('names only keys both catalogues actually carry', () => {
    // ngx-translate renders a missing key as the key, so a hub nobody translated shows the user
    // `navHub.controlled`. The i18n-template-keys check beside this one cannot catch it: this nav
    // resolves `instant(row.key)` from a variable, so its labels are invisible to a scan for
    // `instant('literal')`.
    const keys = PHARMACY_NAV_ROWS.flatMap((row) =>
      isFamily(row) ? [row.key, ...row.tabs.map((tab) => tab.key)] : [row.key],
    );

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
