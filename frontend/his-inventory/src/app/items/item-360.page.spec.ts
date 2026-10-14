import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, Router, convertToParamMap, provideRouter } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { Item360Page, coverTone, lotTone, movementLabelKey, parseTab } from './item-360.page';
import { Item360, Item360Lot } from './item.models';
import { ItemService } from './item.service';
import { PharmacyAvailabilityService } from './pharmacy-availability.service';
import { WarehouseService } from '../warehouses/warehouse.service';

function lot(overrides: Partial<Item360Lot>): Item360Lot {
  return { lotId: 'l', lotNumber: 'LOT', expiryDate: null, daysUntilExpiry: null, isRecallBlocked: false, quantityOnHand: 1, warehouseCount: 1, ...overrides };
}

const DATA: Item360 = {
  item: {
    id: 'item-1',
    code: 'ITEM-1',
    name: 'Acme gloves',
    arabicName: null,
    description: null,
    barcode: null,
    gtin: '01234567890128',
    udiDeviceIdentifier: null,
    udiIssuingAgency: null,
    categoryId: 'c',
    categoryName: 'Consumables',
    categoryArabicName: null,
    baseUomId: 'u',
    baseUomCode: 'EA',
    lotTrackingRequired: true,
    expiryTrackingRequired: true,
    serialTrackingRequired: false,
    manufacturerId: null,
    type: 'Consumable',
    minQuantity: 10,
    unitsPerCarton: null,
    isActive: true,
    createdAt: '2026-01-01T00:00:00Z',
    tags: [],
  } as unknown as Item360['item'],
  summary: { totalOnHand: 70, availableOnHand: 65, quarantinedOnHand: 5, warehouseCount: 2, lotCount: 2, expiringSoonLotCount: 1, openRecallCount: 1, openDocumentCount: 1, lastMovementAt: null },
  balances: [
    { warehouseId: 'wh-b', warehouseCode: 'WH-B', warehouseName: 'B', locationId: null, locationCode: null, stockStatus: 'Quarantine', quantityOnHand: 5 },
    { warehouseId: 'wh-a', warehouseCode: 'WH-A', warehouseName: 'A', locationId: null, locationCode: null, stockStatus: 'Available', quantityOnHand: 50 },
  ],
  lots: [],
  movements: [],
  suppliers: [],
  cover: [],
  openDocuments: [{ kind: 'purchase-order', id: 'po1', number: 'PO-1', status: 'Approved', warehouseId: 'wh-a', warehouseCode: 'WH-A', quantity: 40, outstanding: 30, expectedDate: null, route: '/inventory/purchase-orders/po1' }],
  recalls: [],
  eTag: 'W/"abc"',
  generatedAt: '2026-06-01T08:00:00Z',
};

type PageInternals = {
  data: () => Item360 | null;
  loadError: () => boolean;
  tab: () => string;
  highlightLot: () => string | null;
  prefill: () => Record<string, string>;
  prefillFor: (supplierId: string) => Record<string, string>;
  toAppRoute: (route: string) => string;
  selectTab: (tab: string) => void;
  workspaceTabs: readonly { key: string; labelKey: string }[];
  lotLabel: (l: Item360Lot) => string;
  facts: () => readonly { label: string; value: string | number | null; always?: boolean }[];
  adjustOpen: { (): boolean; set: (value: boolean) => void };
  adjustTarget: () => { id: string; code: string; name: string } | null;
  openAdjust: () => void;
  warehouseOptions: () => readonly { label: string; value: string }[];
};

/**
 * Item 360 (HIS-064) with the template stubbed out: the route's item is read once, `?lot=` opens
 * the lots tab with that row marked, the action buttons carry the item and the first warehouse
 * with available stock, server routes become router links, and the lot/cover judgements match
 * what the tags say.
 */
describe('Item360Page', () => {
  const service = { get360: jest.fn() };
  const pharmacy = { forItem: jest.fn(), panelLabels: () => ({}), toLots: () => [], toAlternatives: () => [] };
  const warehouses = { list: jest.fn() };

  function create(query: Record<string, string> = {}, data: Record<string, unknown> = {}): PageInternals {
    TestBed.configureTestingModule({
      imports: [Item360Page],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ItemService, useValue: service },
        { provide: PharmacyAvailabilityService, useValue: pharmacy },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
        // Read only when somebody presses Adjust, but the injector still has to be able to build it.
        { provide: WarehouseService, useValue: warehouses },
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap({ id: 'item-1' })),
            snapshot: { queryParamMap: convertToParamMap(query), data },
          },
        },
      ],
    });
    TestBed.overrideComponent(Item360Page, { set: { template: '', imports: [] } });
    const fixture = TestBed.createComponent(Item360Page);
    fixture.detectChanges();
    return fixture.componentInstance as unknown as PageInternals;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.get360.mockReturnValue(of(DATA));
    pharmacy.forItem.mockReturnValue(of([]));
    warehouses.list.mockReturnValue(of([{ id: 'wh-a', code: 'WH-A', name: 'Main', arabicName: null }]));
  });

  it('reads the item from the route once and pre-fills actions with the item and the first warehouse holding available stock', () => {
    const page = create();

    expect(service.get360).toHaveBeenCalledWith('item-1', 50, 90);
    expect(page.data()?.item.code).toBe('ITEM-1');
    expect(page.tab()).toBe('stock');
    expect(page.prefill()).toEqual({ itemId: 'item-1', warehouseId: 'wh-a' }); // not the quarantine one listed first
    expect(page.prefillFor('sup-1')).toEqual({ itemId: 'item-1', warehouseId: 'wh-a', supplierId: 'sup-1' });
    expect(page.toAppRoute('/inventory/purchase-orders/po1')).toBe('/purchase-orders/po1');
  });

  describe('the facts strip', () => {
    it('states every figure that has something to say', () => {
      const facts = create().facts();

      expect(facts.map((f) => f.value)).toEqual([70, 65, 5, 1, 1, 1]);
      // On hand is the one figure whose zero is the headline rather than the all-clear.
      expect(facts[0].always).toBe(true);
      expect(facts.slice(1).every((f) => f.always === undefined)).toBe(true);
    });

    it('leaves the zeroes to the strip to drop, keeping on hand regardless', () => {
      // The screenshot case: a healthy item, where five of the six figures were 0 and the tiles
      // still spent half the first screen saying so.
      service.get360.mockReturnValue(
        of({
          ...DATA,
          summary: { ...DATA.summary, availableOnHand: 0, quarantinedOnHand: 0, expiringSoonLotCount: 0, openRecallCount: 0, openDocumentCount: 0 },
        }),
      );

      const facts = create().facts();
      const kept = facts.filter((f) => f.always || f.value !== 0);
      expect(kept).toHaveLength(1);
      expect(kept[0].value).toBe(70);
    });

    it('says nothing at all before the item has loaded', () => {
      service.get360.mockReturnValue(throwError(() => new Error('down')));
      expect(create().facts()).toEqual([]);
    });
  });

  describe('acting on the item without leaving it', () => {
    it('opens the adjust drawer on this page rather than navigating to a form', () => {
      const page = create();
      expect(page.adjustOpen()).toBe(false);

      page.openAdjust();

      expect(page.adjustOpen()).toBe(true);
      expect(page.adjustTarget()).toEqual({ id: 'item-1', code: 'ITEM-1', name: DATA.item.name });
    });

    it('fetches the warehouse list on first open and not again', () => {
      // Most visits here are to read; the list is only wanted by someone who presses an action.
      const page = create();
      expect(warehouses.list).not.toHaveBeenCalled();

      page.openAdjust();
      expect(warehouses.list).toHaveBeenCalledTimes(1);
      expect(page.warehouseOptions()).toEqual([{ label: 'WH-A — Main', value: 'wh-a' }]);

      page.adjustOpen.set(false);
      page.openAdjust();
      expect(warehouses.list).toHaveBeenCalledTimes(1);
    });
  });

  it('opens the stock tab with the lot marked when one is in the URL, and honours ?tab=', () => {
    const withLot = create({ lot: 'LOT-4471' });
    expect(withLot.tab()).toBe('stock');
    expect(withLot.highlightLot()).toBe('LOT-4471');

    TestBed.resetTestingModule();
    expect(create({ tab: 'purchasing' }).tab()).toBe('purchasing');
    expect(parseTab('nonsense')).toBe('stock');
  });

  it('still honours every name a tab used to have', () => {
    // These five are out in bookmarks and handover notes. Falling back to the default tab instead
    // would look like the link simply opening the item, which nobody reports.
    expect(parseTab('movements')).toBe('history');
    expect(parseTab('suppliers')).toBe('purchasing');
    expect(parseTab('overview')).toBe('stock');
    expect(parseTab('lots')).toBe('stock');
    expect(parseTab('documents')).toBe('purchasing');

    expect(create({ tab: 'movements' }).tab()).toBe('history');
    TestBed.resetTestingModule();
    expect(create({ tab: 'lots' }).tab()).toBe('stock');
  });

  it('changes tab without writing the URL itself -- the workspace shell owns ?tab=', () => {
    const page = create();
    const navigate = jest.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    page.selectTab('history');

    expect(page.tab()).toBe('history');
    // The shell writes ?tab= from its own effect so a KPI tile, a cross-link and the tab strip
    // cannot each decide differently, and so the tab read out of the URL on load is not written
    // straight back. Pinned in inventory-workspace.component.spec.ts.
    expect(navigate).not.toHaveBeenCalled();
  });

  it('hands the shell every tab, keyed as it appears in ?tab=', () => {
    const page = create();

    expect(page.workspaceTabs.map((t) => t.key)).toEqual([
      'profile',
      'identification',
      'stock',
      'purchasing',
      'history',
    ]);
    expect(page.workspaceTabs.map((t) => t.labelKey)).toEqual([
      'item360.tabs.profile',
      'item360.tabs.identification',
      'item360.tabs.stock',
      'item360.tabs.purchasing',
      'item360.tabs.history',
    ]);
  });

  it('opens the tab the route asks for, and lets ?tab= override it', () => {
    // `/items/:id` is where someone goes to work on the item; `/items/:id/360` to look at its
    // stock. Both load this page, so the route carries the difference.
    expect(create({}, { defaultTab: 'profile' }).tab()).toBe('profile');

    TestBed.resetTestingModule();
    expect(create({ tab: 'history' }, { defaultTab: 'profile' }).tab()).toBe('history');

    TestBed.resetTestingModule();
    expect(create({}, {}).tab()).toBe('stock');
  });

  it('judges lots and cover the way the tags say', () => {
    const page = create();

    expect(lotTone(lot({ isRecallBlocked: true }), 90)).toBe('danger');
    expect(lotTone(lot({ daysUntilExpiry: -1 }), 90)).toBe('danger');
    expect(lotTone(lot({ daysUntilExpiry: 20 }), 90)).toBe('warn');
    expect(lotTone(lot({ daysUntilExpiry: 400 }), 90)).toBe('secondary');
    expect(page.lotLabel(lot({ daysUntilExpiry: 20 }))).toBe('item360.lots.expiringSoon');
    expect(page.lotLabel(lot({ isRecallBlocked: true, daysUntilExpiry: 20 }))).toBe('item360.lots.blocked');

    expect(coverTone('Short')).toBe('danger');
    expect(coverTone('Covered')).toBe('success');
    expect(coverTone('Unknown')).toBe('neutral');
    expect(movementLabelKey('Issue')).toBe('ledger.transactionTypes.outboundIssue');
    expect(movementLabelKey('Disposal')).toBe('Disposal');
  });

  it('asks the pharmacy what it can dispense only for a drug item (HIS-072)', () => {
    create();
    expect(pharmacy.forItem).not.toHaveBeenCalled();
    TestBed.resetTestingModule();

    service.get360.mockReturnValue(of({ ...DATA, item: { ...DATA.item, type: 'Drug' } }));
    pharmacy.forItem.mockReturnValue(of([{ pharmacyLocationId: 'loc-1', locationCode: 'OPD', locationNameEn: 'Outpatient', warehouseId: 'wh-a', asOf: '2026-06-01T08:00:00Z', products: [] }]));
    const page = create() as unknown as { pharmacyAvailability: () => unknown[] | null };
    expect(pharmacy.forItem).toHaveBeenCalledWith('item-1');
    expect(page.pharmacyAvailability()?.length).toBe(1);
  });

  it('says so when the item cannot be loaded', () => {
    service.get360.mockReturnValue(throwError(() => new Error('down')));
    const page = create();
    expect(page.loadError()).toBe(true);
    expect(page.data()).toBeNull();
  });
});
