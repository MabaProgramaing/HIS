import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { GREENLAND_APP_CONFIG, PermissionService, ToastService, type GreenLandAppConfig } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { LedgerService } from '../ledger/ledger.service';
import { WarehouseService } from '../warehouses/warehouse.service';
import { BarcodeService } from '../barcodes/barcode.service';
import { PurchaseOrderService } from '../purchase-orders/purchase-order.service';
import { RfqService } from '../rfqs/rfq.service';
import { WarehouseTransferService } from '../warehouse-transfers/warehouse-transfer.service';
import { InventoryPageComponent } from '../shared/inventory-page.component';
import { Item360Page } from './item-360.page';
import { Item360 } from './item.models';
import { ItemService } from './item.service';
import { PharmacyAvailabilityService } from './pharmacy-availability.service';

/** Stands in for the module frame, which otherwise drags in the whole app shell and its services. */
@Component({ selector: 'his-inventory-page', template: '<ng-content />' })
class StubInventoryPage {
  readonly bare = input<string | boolean>('');
  readonly title = input('');
  readonly subtitle = input<string | undefined>(undefined);
}

const DATA: Item360 = {
  item: {
    id: 'item-1',
    code: 'ITEM-1',
    name: 'Acme gloves',
    arabicName: null,
    categoryName: 'Consumables',
    unitOfMeasureName: 'Box',
    isActive: true,
    isDrug: false,
  } as Item360['item'],
  summary: {
    totalOnHand: 10,
    availableOnHand: 8,
    quarantinedOnHand: 2,
    warehouseCount: 1,
    lotCount: 1,
    expiringSoonLotCount: 0,
    openRecallCount: 0,
    openDocumentCount: 0,
    lastMovementAt: null,
  },
  balances: [
    {
      warehouseId: 'wh-a',
      warehouseCode: 'MAIN',
      warehouseName: 'Main',
      locationId: null,
      locationCode: null,
      stockStatus: 'Available',
      quantityOnHand: 8,
    } as Item360['balances'][number],
  ],
  lots: [],
  movements: [],
  suppliers: [],
  cover: [],
  openDocuments: [],
  recalls: [],
  etag: 'W/"x"',
  generatedAt: new Date().toISOString(),
} as unknown as Item360;

/** Enough of an analysis for the History tab to render; the figures are the backend's business. */
const ANALYSIS = {
  itemId: 'item-1',
  itemCode: 'ITEM-1',
  itemName: 'Acme gloves',
  itemArabicName: null,
  monthsAnalyzed: 12,
  currentStockOnHand: 8,
  averageDailyIssueQuantity: 0,
  daysOfStockRemaining: null,
  turnoverRate: 0,
  totalIssuedInPeriod: 0,
  totalReceivedInPeriod: 0,
  periodOverPeriodIssueTrendPercent: 0,
  peakIssueMonth: null,
  peakIssueYear: null,
  peakIssueQuantity: 0,
  monthlyBreakdown: [],
  warehouseBreakdown: [],
};

/**
 * The class-level spec (`item-360.page.spec.ts`) stubs the template out entirely, so nothing there
 * notices if the markup breaks. That mattered once the page moved onto `his-inventory-workspace`:
 * the sticky header became a projected slot and each tab panel became an `ng-template` the shell
 * renders, both of which are template-only changes.
 *
 * Two things are worth proving at runtime rather than trusting to the compiler. The header still
 * reaches its slot through content projection; and the `@if (data(); as data)` alias is still in
 * scope *inside* the new templates, which is where a panel would silently lose the item it renders.
 */
const testConfig: GreenLandAppConfig = {
  apiBaseUrl: 'http://localhost:5080/api/v1',
  shellUrl: 'http://localhost:4200',
  moduleCode: 'test',
  production: false,
};

describe('Item360Page rendering', () => {
  const service = { get360: jest.fn() };
  const pharmacy = { forItem: jest.fn(), panelLabels: () => ({}), toLots: () => [], toAlternatives: () => [] };
  const ledger = { getItemMovementAnalysis: jest.fn() };

  function create(query: Record<string, string> = {}, granted: (code: string) => boolean = () => true) {
    TestBed.configureTestingModule({
      imports: [Item360Page],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: GREENLAND_APP_CONFIG, useValue: testConfig },
        { provide: ItemService, useValue: service },
        { provide: PharmacyAvailabilityService, useValue: pharmacy },
        { provide: LedgerService, useValue: ledger },
        // The header hosts the adjust drawer and the order and transfer dialogs, so their services
        // have to be buildable even in the tests that never press anything. This is the price of
        // hosting concrete components -- there is no dialog service in this app to host them behind.
        { provide: WarehouseService, useValue: { list: () => of([]) } },
        { provide: PurchaseOrderService, useValue: { create: jest.fn() } },
        { provide: WarehouseTransferService, useValue: { create: jest.fn() } },
        { provide: BarcodeService, useValue: { list: () => of([]), listTemplates: () => of([]) } },
        { provide: RfqService, useValue: { create: jest.fn(), send: jest.fn() } },
        { provide: ToastService, useValue: { success: jest.fn(), error: jest.fn(), info: jest.fn() } },
        { provide: PermissionService, useValue: { hasPermission: granted } },
        {
          provide: ActivatedRoute,
          useValue: {
            paramMap: of(convertToParamMap({ id: 'item-1' })),
            snapshot: { queryParamMap: convertToParamMap(query), data: {} },
          },
        },
      ],
    });

    TestBed.overrideComponent(Item360Page, {
      remove: { imports: [InventoryPageComponent] },
      add: { imports: [StubInventoryPage] },
    });

    const fixture = TestBed.createComponent(Item360Page);
    fixture.detectChanges();
    return fixture;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.get360.mockReturnValue(of(DATA));
    pharmacy.forItem.mockReturnValue(of([]));
    ledger.getItemMovementAnalysis.mockReturnValue(of(ANALYSIS));
  });

  afterEach(() => {
    TestBed.resetTestingModule();
  });

  it('renders the subject header into the workspace header slot', () => {
    const fixture = create();

    const header = fixture.nativeElement.querySelector('.item-360__header');
    expect(header).not.toBeNull();
    expect(header.closest('his-inventory-workspace')).not.toBeNull();
  });

  it('renders every tab through the shell', () => {
    const fixture = create();

    const labels = Array.from(fixture.nativeElement.querySelectorAll('p-tab') as NodeListOf<HTMLElement>).map((tab) =>
      (tab.textContent ?? '').trim(),
    );

    expect(labels).toEqual([
      'item360.tabs.profile',
      'item360.tabs.identification',
      'item360.tabs.stock',
      'item360.tabs.purchasing',
      'item360.tabs.history',
    ]);
  });

  it('renders the opened panel with the item still in scope', () => {
    // The balances table lives in the overview panel and reads `data.balances`, so a broken alias
    // would leave the panel empty rather than failing loudly.
    const fixture = create();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Main');
  });

  it('does not render a panel that was never opened', () => {
    const fixture = create();

    const panels = fixture.nativeElement.querySelectorAll('p-tabpanel');
    const filled = Array.from(panels as NodeListOf<HTMLElement>).filter(
      (panel) => (panel.textContent ?? '').trim().length > 0,
    );

    expect(panels.length).toBe(5);
    expect(filled.length).toBe(1);
  });

  it('opens the lots panel directly when the URL names a lot', () => {
    const fixture = create({ lot: 'LOT-4471' });

    const panels = Array.from(fixture.nativeElement.querySelectorAll('p-tabpanel') as NodeListOf<HTMLElement>);
    const filled = panels.filter((panel) => (panel.textContent ?? '').trim().length > 0);

    // PrimeNG ids a panel `<tabsId>_tabpanel_<value>`, which is the only place the tab key survives
    // into the DOM.
    expect(filled.length).toBe(1);
    expect(filled[0].getAttribute('id')).toMatch(/_tabpanel_stock$/);
  });

  it('composes the stock code from the subject item and each balance row', () => {
    // The item is the page, so the code cannot come from the row -- the row has no item. This is
    // the one screen showing every place one item is held at once, which makes it where someone
    // looks the code up before going to fetch it.
    const fixture = create({ tab: 'stock' });

    const codes = Array.from(
      fixture.nativeElement.querySelectorAll('.item-360__code') as NodeListOf<HTMLElement>,
    ).map((cell) => (cell.textContent ?? '').trim());

    expect(codes).toContain('MAIN-ITEM-1');
  });

  it('shows the movement analysis in the History tab', () => {
    // It is a second read, so it must not happen until this tab is the one on screen.
    const fixture = create({ tab: 'history' });

    expect(fixture.nativeElement.querySelector('his-inventory-item-movement-analysis')).not.toBeNull();
    expect(ledger.getItemMovementAnalysis).toHaveBeenCalledWith('item-1', 12);
  });

  it('leaves the analysis out for someone without inventory:reports:read', () => {
    // The route is guarded on inventory:items:read; the query behind the analysis needs its own
    // permission, so rendering it regardless would turn a consolidated tab into a guaranteed 403.
    const fixture = create({ tab: 'history' }, (code) => code !== 'inventory:reports:read');

    expect(fixture.nativeElement.querySelector('his-inventory-item-movement-analysis')).toBeNull();
    expect(ledger.getItemMovementAnalysis).not.toHaveBeenCalled();
  });

  it('does not read the analysis for a tab nobody opened', () => {
    create();

    expect(ledger.getItemMovementAnalysis).not.toHaveBeenCalled();
  });
});
