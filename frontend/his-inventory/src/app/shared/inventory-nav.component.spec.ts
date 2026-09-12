import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { InventoryNavComponent } from './inventory-nav.component';
import { NavBadgeService } from './nav-badge.service';

/**
 * The nav shipped with all 45 links visible to everyone, which was survivable only because every
 * inventory permission belonged to Administrator alone. Now that real roles exist, an unfiltered nav
 * would hand a storekeeper forty links that 403 — worse than the single-role state it replaced.
 *
 * The heading behaviour is the part worth pinning rather than the filtering: only the first entry of
 * a section carries its `groupKey`, so a naive filter that removed that entry would fold the rest of
 * the section into the one above it, which reads as a layout bug rather than a permissions one.
 */
describe('InventoryNavComponent', () => {
  const badgeService = {
    ensurePolling: () => undefined,
    counts: () => counts,
    badge: (key: string) => (counts as Record<string, number> | null)?.[key] || undefined,
  };
  let counts: Record<string, number> | null = null;

  function createWith(codes: string[]) {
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
    return (fixture.componentInstance as unknown as { items: () => { routerLink: string; group?: string; badge?: number }[] })['items']();
  }

  afterEach(() => {
    counts = null;
    TestBed.resetTestingModule();
  });

  it('shows nothing to a user holding no inventory permissions', () => {
    expect(createWith([])).toHaveLength(0);
  });

  it('shows only the links whose permission the user holds', () => {
    const items = createWith(['inventory:items:read', 'inventory:suppliers:read']);

    expect(items.map((i) => i.routerLink).sort()).toEqual(['/items', '/suppliers']);
  });

  it('re-seats a section heading onto the first entry that survives filtering', () => {
    // Items leads Master Data and carries its groupKey. Hide Items and the heading must move to
    // Suppliers rather than vanishing and leaving Suppliers filed under the section above.
    const items = createWith(['inventory:suppliers:read']);

    expect(items).toHaveLength(1);
    expect(items[0].routerLink).toBe('/suppliers');
    expect(items[0].group).toBeTruthy();
  });

  it('renders no heading for a section whose entries are all hidden', () => {
    // Dashboard is the whole of Overview for these purposes; granting only it must not drag any
    // other section's heading along.
    const items = createWith(['inventory:dashboard:read']);

    expect(items).toHaveLength(1);
    expect(items[0].routerLink).toBe('/dashboard');
    expect(items.filter((i) => i.group).length).toBe(1);
  });

  it('gives each visible section exactly one heading', () => {
    const items = createWith([
      'inventory:items:read',
      'inventory:suppliers:read',
      'inventory:manufacturers:read',
      'inventory:requisitions:read',
      'inventory:rfqs:read',
    ]);

    const headings = items.filter((i) => i.group).map((i) => i.group);

    // Master Data and Procurement — two sections, two headings, no repeats.
    expect(headings).toHaveLength(2);
    expect(new Set(headings).size).toBe(2);
  });

  it('badges a queue entry with its count and leaves non-queue entries unbadged', () => {
    counts = { receiptsAwaitingInspection: 4, asnsAnnounced: 0 };

    const items = createWith(['inventory:goods-receipts:read', 'inventory:asn:read', 'inventory:items:read']);

    expect(items.find((i) => i.routerLink === '/goods-receipts')?.badge).toBe(4);
    // Zero is no badge: gl-module-nav never renders "0".
    expect(items.find((i) => i.routerLink === '/asns')?.badge).toBeUndefined();
    expect(items.find((i) => i.routerLink === '/items')?.badge).toBeUndefined();
  });

  it('renders the eight workflow sections for a user who can see one entry in each', () => {
    const items = createWith([
      'inventory:dashboard:read', 'inventory:items:read', 'inventory:requisitions:read', 'inventory:goods-receipts:read',
      'inventory:issues:read', 'inventory:cycle-counts:read', 'inventory:reports:read', 'inventory:analytics:read',
    ]);

    const headings = items.filter((i) => i.group).map((i) => i.group as string);

    expect(new Set(headings).size).toBe(8);
  });
});
