import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { AuthService } from '@greenland/his-shared';
import { provideTranslateService } from '@ngx-translate/core';
import { of, throwError } from 'rxjs';
import { DashboardPage } from './dashboard.page';
import { CoverHeatmap, DashboardOverview } from './dashboard.models';
import { DashboardService } from './dashboard.service';

const OVERVIEW: DashboardOverview = {
  expiringWithinDays: 30,
  generatedAt: '2026-09-14T12:00:00Z',
  tiles: [
    { key: 'pendingReceipts', count: 2, route: '/inventory/asns', queryParams: { status: 'Announced' } },
    { key: 'stockOuts', count: 0, route: '/inventory/warehouse-shortages', queryParams: { severity: 'stockOut' } },
    { key: 'expiring', count: 3, route: '/inventory/expiring-stock', queryParams: { days: '30' } },
  ],
  alerts: [
    {
      id: 'n1',
      title: 'Stock below its reorder point',
      body: 'MAIN: 2 items',
      deepLink: '/inventory/warehouse-shortages',
      createdAt: '2026-09-14T11:00:00Z',
      readAt: null,
    },
    {
      id: 'n2',
      title: 'Pharmacy recall follow-up',
      body: 'REC-1',
      deepLink: '/pharmacy/recalls/abc',
      createdAt: '2026-09-14T10:00:00Z',
      readAt: '2026-09-14T10:30:00Z',
    },
  ],
};

const HEATMAP: CoverHeatmap = {
  windowDays: 30,
  warehouses: [{ id: 'wh1', code: 'MAIN', name: 'Main store', arabicName: null }],
  categories: [{ id: 'c1', code: 'DRG', name: 'Drugs', arabicName: null }],
  cells: [{ warehouseId: 'wh1', categoryId: 'c1', coverDays: 12, onHand: 120, averageDailyConsumption: 10, itemCount: 4, status: 'Tight' }],
};

/**
 * The page's decisions with the template stubbed out (HIS-061): one overview request feeds the
 * tiles in urgency order and the alert feed, the heatmap is a second request that fails on its
 * own, in-app links are router links while links into another module are not, and selecting a
 * heatmap cell opens replenishment for that warehouse.
 */
describe('DashboardPage', () => {
  const service = {
    getOverview: jest.fn(),
    getCoverHeatmap: jest.fn(),
    getTopConsumedItems: jest.fn(),
    getConsumptionTrend: jest.fn(),
    getStockMovementByWarehouse: jest.fn(),
  };

  function create(): DashboardPage {
    TestBed.configureTestingModule({
      imports: [DashboardPage],
      providers: [
        provideRouter([]),
        provideTranslateService({ lang: 'en', fallbackLang: 'en' }),
        { provide: DashboardService, useValue: service },
        { provide: AuthService, useValue: { currentUser: () => ({ username: 'nurse.a' }) } },
      ],
    });
    TestBed.overrideComponent(DashboardPage, { set: { template: '', imports: [] } });

    const fixture = TestBed.createComponent(DashboardPage);
    fixture.detectChanges();
    return fixture.componentInstance;
  }

  beforeEach(() => {
    jest.clearAllMocks();
    service.getOverview.mockReturnValue(of(OVERVIEW));
    service.getCoverHeatmap.mockReturnValue(of(HEATMAP));
    service.getTopConsumedItems.mockReturnValue(of({ monthsBack: 3, warehouseId: null, items: [] }));
    service.getConsumptionTrend.mockReturnValue(of({ monthsBack: 12, itemId: null, warehouseId: null, monthlyTrend: [] }));
    service.getStockMovementByWarehouse.mockReturnValue(of({ monthsBack: 3, warehouses: [] }));
  });

  it('loads the overview once and reads the tiles in urgency order with in-app routes', () => {
    const page = create() as unknown as {
      tiles: () => DashboardOverview['tiles'];
      tileRoute: (t: DashboardOverview['tiles'][number]) => string | null;
      tileLabel: (t: DashboardOverview['tiles'][number]) => string;
      allClear: () => boolean;
      loading: () => boolean;
    };

    expect(service.getOverview).toHaveBeenCalledTimes(1);
    expect(page.loading()).toBe(false);
    expect(page.tiles().map((t) => t.key)).toEqual(['stockOuts', 'expiring', 'pendingReceipts']);
    expect(page.tileRoute(page.tiles()[1])).toBe('/expiring-stock');
    expect(page.tileLabel(page.tiles()[1])).toBe('dashboard.tiles.expiring');
    expect(page.allClear()).toBe(false);
  });

  it('says all clear only when every tile is zero and nothing failed', () => {
    service.getOverview.mockReturnValue(of({ ...OVERVIEW, tiles: OVERVIEW.tiles.map((t) => ({ ...t, count: 0 })) }));
    const page = create() as unknown as { allClear: () => boolean };
    expect(page.allClear()).toBe(true);
  });

  it('keeps an alert into another module as a plain link and folds the heatmap for the grid', () => {
    const page = create() as unknown as {
      alerts: () => DashboardOverview['alerts'];
      alertRoute: (a: DashboardOverview['alerts'][number]) => string | null;
      heatmapView: () => { rows: unknown[]; cells: { value: number | null; tone: string }[] } | null;
      heatmapLoading: () => boolean;
    };

    expect(page.alerts()).toHaveLength(2);
    expect(page.alertRoute(page.alerts()[0])).toBe('/warehouse-shortages');
    expect(page.alertRoute(page.alerts()[1])).toBeNull();

    expect(page.heatmapLoading()).toBe(false);
    expect(page.heatmapView()?.rows).toHaveLength(1);
    expect(page.heatmapView()?.cells[0]).toMatchObject({ value: 12, tone: 'warning' });
  });

  /**
   * HIS-194. The caption used to be a sentence in two locale files naming 10, 3 and 12, while all three
   * are request parameters. These assert the value handed to the caption is the one the response
   * carried -- the catalogue half is guarded in dashboard-caption-window.spec.ts.
   */
  it('reads each chart window from the response, not from a number of its own', () => {
    service.getTopConsumedItems.mockReturnValue(of({ monthsBack: 6, warehouseId: null, items: [{ rank: 1 }, { rank: 2 }] }));
    service.getConsumptionTrend.mockReturnValue(of({ monthsBack: 24, itemId: null, warehouseId: null, monthlyTrend: [] }));
    service.getStockMovementByWarehouse.mockReturnValue(of({ monthsBack: 6, warehouses: [] }));

    const page = create() as unknown as {
      topConsumedItemsMonths: () => number | null;
      topConsumedItemsCount: () => number;
      consumptionTrendMonths: () => number | null;
      stockMovementMonths: () => number | null;
    };

    // A caller asking for six months used to read a caption that said three.
    expect(page.topConsumedItemsMonths()).toBe(6);
    expect(page.consumptionTrendMonths()).toBe(24);
    expect(page.stockMovementMonths()).toBe(6);

    // "Top N" is the bars on screen, since the server reports the window but not the limit.
    expect(page.topConsumedItemsCount()).toBe(2);
  });

  it('asks for no window at all, so the server owns the default', () => {
    // The client used to retype 10, 3 and 12 -- defaults that agreed with the handler's clamp by
    // coincidence. Sending nothing is what keeps one default instead of two.
    create();

    expect(service.getTopConsumedItems).toHaveBeenCalledWith();
    expect(service.getConsumptionTrend).toHaveBeenCalledWith();
    expect(service.getStockMovementByWarehouse).toHaveBeenCalledWith();
  });

  it('has no window to state before its report arrives, and says nothing rather than guessing', () => {
    service.getTopConsumedItems.mockReturnValue(throwError(() => new Error('boom')));

    const page = create() as unknown as { topConsumedItemsMonths: () => number | null; topConsumedItemsCount: () => number };

    // The template hides the caption on null -- a sentence with a blank where the number goes would be
    // worse than no sentence, and a fallback number would be the third copy this task removed.
    expect(page.topConsumedItemsMonths()).toBeNull();
    expect(page.topConsumedItemsCount()).toBe(0);
  });

  it('opens replenishment for the warehouse behind a selected heatmap cell', () => {
    const page = create() as unknown as { openCoverCell: (cell: { rowId: string; columnId: string; value: number | null }) => void };
    const navigate = jest.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    page.openCoverCell({ rowId: 'wh1', columnId: 'c1', value: 12 });

    expect(navigate).toHaveBeenCalledWith(['/replenishment'], { queryParams: { warehouseId: 'wh1', categoryId: 'c1' } });
  });

  it('reports an overview failure without losing the heatmap, and a heatmap failure without losing the overview', () => {
    service.getOverview.mockReturnValue(throwError(() => new Error('boom')));
    let page = create() as unknown as { loadError: () => string | null; tiles: () => unknown[]; heatmapView: () => unknown };
    expect(page.loadError()).toBe('dashboard.partialDataError');
    expect(page.tiles()).toEqual([]);
    expect(page.heatmapView()).not.toBeNull();

    TestBed.resetTestingModule();
    service.getOverview.mockReturnValue(of(OVERVIEW));
    service.getCoverHeatmap.mockReturnValue(throwError(() => new Error('boom')));
    page = create() as unknown as { loadError: () => string | null; tiles: () => unknown[]; heatmapView: () => unknown };
    expect(page.loadError()).toBeNull();
    expect(page.tiles()).toHaveLength(3);
    expect(page.heatmapView()).toBeNull();
  });
});
