import * as fs from 'fs';
import * as path from 'path';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryNavComponent } from './inventory-nav.component';
import { INVENTORY_NAV_ROWS, InventoryNavEntry, isFamily } from './inventory-nav.data';
import { NavBadgeService } from './nav-badge.service';

/**
 * The nav was 50 flat rows under six headings; it is now 12 rows, eleven of them families that draw
 * their pages as a tab bar. The filtering is the part worth pinning, and families make it subtler
 * than it was: a row now stands for several pages, so "hide what the caller cannot open" has to
 * reach inside the row rather than just drop it.
 *
 * Three failure modes are specific to families and each is covered below: a row that survives with
 * no openable tabs behind it; a row whose link points at a tab the caller cannot open (which would
 * send them to /access-denied from their own sidebar); and a family badge that double-counts a queue
 * two of its tabs both name.
 */
describe('InventoryNavComponent', () => {
  const badgeService = {
    ensurePolling: () => undefined,
    counts: () => counts,
    badge: (key: string) => (counts as Record<string, number> | null)?.[key] || undefined,
  };
  let counts: Record<string, number> | null = null;

  interface RenderedItem {
    label: string;
    routerLink: string;
    badge?: number;
    tabs?: readonly { label: string; routerLink: string }[];
  }

  function createWith(codes: string[]): RenderedItem[] {
    const permissions = new Set(codes);

    TestBed.configureTestingModule({
      imports: [InventoryNavComponent],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: PermissionService, useValue: { hasPermission: (c: string) => permissions.has(c) } },
        { provide: NavBadgeService, useValue: badgeService },
      ],
    });

    const fixture = TestBed.createComponent(InventoryNavComponent);
    fixture.detectChanges();

    // `items` is protected; bracket access is the standard way to read it without widening the API.
    return (fixture.componentInstance as unknown as { items: () => RenderedItem[] })['items']();
  }

  /** Every entry in the data, families flattened -- the set a fully-permissioned user would see. */
  const allEntries: InventoryNavEntry[] = INVENTORY_NAV_ROWS.flatMap((row) =>
    isFamily(row) ? row.tabs : [row],
  );

  afterEach(() => {
    counts = null;
    TestBed.resetTestingModule();
  });

  it('shows nothing to a user holding no inventory permissions', () => {
    expect(createWith([])).toHaveLength(0);
  });

  it('drops a family whose every tab the caller may not open', () => {
    // Only the dashboard is granted, so all eleven families must disappear entirely rather than
    // leaving rows that lead to /access-denied.
    const items = createWith(['inventory:dashboard:read']);

    expect(items).toHaveLength(1);
    expect(items[0].routerLink).toBe('/dashboard');
    expect(items[0].tabs).toBeUndefined();
  });

  it('keeps only the tabs the caller may open', () => {
    const items = createWith(['inventory:items:read', 'inventory:barcodes:read']);

    expect(items).toHaveLength(1);
    expect(items[0].tabs?.map((tab) => tab.routerLink)).toEqual(['/items', '/barcodes']);
  });

  it('points a family row at the first tab that survived filtering, not the first one listed', () => {
    // Manufacturers is the last tab of Supply base; the first three are hidden. The row has to open
    // manufacturers, because a sidebar row that 403s is worse than no row at all.
    const items = createWith(['inventory:manufacturers:read']);

    expect(items).toHaveLength(1);
    expect(items[0].routerLink).toBe('/manufacturers');
    expect(items[0].tabs?.map((tab) => tab.routerLink)).toEqual(['/manufacturers']);
  });

  it('opens the department requisition for the one role that holds only that grant', () => {
    // Department Requester is the narrowest real role and the sharpest case for the rule above: its
    // only Fulfilment grant is the last-but-two tab, and the row must still work for it.
    const items = createWith(['inventory:department-requisitions:read']);

    expect(items).toHaveLength(1);
    expect(items[0].routerLink).toBe('/department-requisitions');
  });

  it('leaves the dashboard first and outside every family', () => {
    const items = createWith(['inventory:dashboard:read', 'inventory:items:read']);

    expect(items[0].routerLink).toBe('/dashboard');
    expect(items[0].tabs).toBeUndefined();
    expect(items[1].tabs).toBeTruthy();
  });

  it('renders thirteen rows for a user who holds everything', () => {
    // The whole point of the change is this number: 50 rows became 12, and no page was lost -- the
    // tab counts below add back up to the original 50 entries. The hospital map (shared with the
    // EMR) is the thirteenth row and the 51st page.
    const items = createWith(allEntries.map((entry) => entry.permission));

    expect(items).toHaveLength(13);

    const pages = items.flatMap((item) => item.tabs?.map((tab) => tab.routerLink) ?? [item.routerLink]);

    expect(pages).toHaveLength(51);
    expect(new Set(pages).size).toBe(51);
  });

  it('carries a visible tab queue count up onto its family row', () => {
    // The row no longer names goods receipts, so without this the four waiting receipts would be
    // invisible until the family was opened.
    counts = { receiptsAwaitingInspection: 4 };

    const items = createWith(['inventory:goods-receipts:read']);

    expect(items[0].badge).toBe(4);
  });

  it('counts a queue once even when two tabs of the family name it', () => {
    // Goods receipts and inspections both badge receiptsAwaitingInspection: it is one queue reached
    // two ways, and adding it twice would claim eight receipts are waiting when four are.
    counts = { receiptsAwaitingInspection: 4 };

    const items = createWith(['inventory:goods-receipts:read', 'inventory:inspect:read']);

    expect(items[0].badge).toBe(4);
  });

  it('adds up the distinct queues inside one family', () => {
    counts = { receiptsAwaitingInspection: 4, asnsAnnounced: 3 };

    const items = createWith(['inventory:goods-receipts:read', 'inventory:asn:read']);

    expect(items[0].badge).toBe(7);
  });

  it('renders no badge for a family whose queues are all empty', () => {
    // Zero is no badge: gl-module-nav never renders "0".
    counts = { asnsAnnounced: 0 };

    const items = createWith(['inventory:asn:read', 'inventory:items:read']);

    expect(items.every((item) => item.badge === undefined)).toBe(true);
  });

  it('gives every row a unique link, because the link is the menu track key', () => {
    // gl-module-nav tracks its @for by routerLink. Two rows sharing one would make Angular reuse
    // the wrong DOM node, and a family's link is computed rather than written down -- so it is worth
    // asserting rather than assuming.
    const items = createWith(allEntries.map((entry) => entry.permission));
    const links = items.map((item) => item.routerLink);

    expect(new Set(links).size).toBe(links.length);
  });

  it('files every page under exactly one row, and loses none of them', () => {
    const links = allEntries.map((entry) => entry.routerLink);

    expect(links).toHaveLength(51);
    expect(new Set(links).size).toBe(51);
    expect(INVENTORY_NAV_ROWS.filter(isFamily)).toHaveLength(11);
  });

  it('names only keys both catalogues actually carry', () => {
    // ngx-translate renders a missing key as the key, so a hub nobody translated shows the user
    // `navHub.receiving`. The i18n-template-keys check cannot catch it: this nav resolves
    // `instant(row.key)` from a variable, so its labels are invisible to a scan for
    // `instant('literal')`.
    const keys = INVENTORY_NAV_ROWS.flatMap((row) =>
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

  it('leaves no navGroup key behind in either catalogue', () => {
    // The headings are gone with the sections. A stale block is dead weight that reads like a
    // feature to the next person who greps for it.
    for (const lang of ['en', 'ar']) {
      const catalogue = JSON.parse(
        fs.readFileSync(path.join(__dirname, `../../../public/i18n/${lang}.json`), 'utf-8'),
      );

      expect(catalogue['navGroup']).toBeUndefined();
    }
  });
});
