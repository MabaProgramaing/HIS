import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { PermissionService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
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
describe('Item360Page rendering', () => {
  const service = { get360: jest.fn() };
  const pharmacy = { forItem: jest.fn(), panelLabels: () => ({}), toLots: () => [], toAlternatives: () => [] };

  function create(query: Record<string, string> = {}) {
    TestBed.configureTestingModule({
      imports: [Item360Page],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: ItemService, useValue: service },
        { provide: PharmacyAvailabilityService, useValue: pharmacy },
        { provide: PermissionService, useValue: { hasPermission: () => true } },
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
      'item360.tabs.overview',
      'item360.tabs.lots',
      'item360.tabs.movements',
      'item360.tabs.suppliers',
      'item360.tabs.documents',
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

    expect(panels.length).toBe(7);
    expect(filled.length).toBe(1);
  });

  it('opens the lots panel directly when the URL names a lot', () => {
    const fixture = create({ lot: 'LOT-4471' });

    const panels = Array.from(fixture.nativeElement.querySelectorAll('p-tabpanel') as NodeListOf<HTMLElement>);
    const filled = panels.filter((panel) => (panel.textContent ?? '').trim().length > 0);

    // PrimeNG ids a panel `<tabsId>_tabpanel_<value>`, which is the only place the tab key survives
    // into the DOM.
    expect(filled.length).toBe(1);
    expect(filled[0].getAttribute('id')).toMatch(/_tabpanel_lots$/);
  });
});
