import { CoverHeatmap, DashboardTile } from './dashboard.models';
import { TILE_ORDER, TILE_PRESENTATION, coverTone, orderTiles, toAppRoute, toHeatmapView } from './dashboard-overview';

/**
 * The presentation rules behind the HIS-061 dashboard, held without a template: the server's
 * absolute routes become in-app router links (and links into another module do not), tiles read in
 * urgency order whatever order they arrive in, and the heatmap is shaded by the server's judgement
 * rather than by the number alone.
 */
describe('dashboard-overview', () => {
  it('strips the app base from a server route and leaves other modules alone', () => {
    expect(toAppRoute('/inventory/warehouse-shortages')).toBe('/warehouse-shortages');
    expect(toAppRoute('/inventory/recalls/abc')).toBe('/recalls/abc');
    expect(toAppRoute('/inventory')).toBe('/');
    expect(toAppRoute('/pharmacy/recalls')).toBeNull();
    expect(toAppRoute('/inventoryx/items')).toBeNull();
  });

  it('orders tiles urgency-first and drops keys this build cannot draw', () => {
    const tiles = [
      { key: 'pendingReceipts', count: 2, route: '/inventory/asns', queryParams: {} },
      { key: 'stockOuts', count: 1, route: '/inventory/warehouse-shortages', queryParams: { severity: 'stockOut' } },
      { key: 'somethingNew', count: 9, route: '/inventory/x', queryParams: {} } as unknown as DashboardTile,
    ] as DashboardTile[];

    expect(orderTiles(tiles).map((t) => t.key)).toEqual(['stockOuts', 'pendingReceipts']);
    expect(TILE_ORDER.every((key) => key in TILE_PRESENTATION)).toBe(true);
    expect(TILE_PRESENTATION.stockOuts.tone).toBe('danger');
    expect(TILE_PRESENTATION.pendingReceipts.tone).toBe('primary');
  });

  it('maps the cover status to a tone, with unknown consumption neutral', () => {
    expect(coverTone('Short')).toBe('danger');
    expect(coverTone('Tight')).toBe('warning');
    expect(coverTone('Covered')).toBe('success');
    expect(coverTone('Unknown')).toBe('neutral');
  });

  it('folds the heatmap into rows, columns and shaded cells, keeping "no data" empty rather than zero', () => {
    const heatmap: CoverHeatmap = {
      windowDays: 30,
      warehouses: [{ id: 'wh1', code: 'MAIN', name: 'Main store', arabicName: 'المستودع الرئيسي' }],
      categories: [
        { id: 'c1', code: 'DRG', name: 'Drugs', arabicName: null },
        { id: 'c2', code: 'CON', name: 'Consumables', arabicName: null },
      ],
      cells: [
        { warehouseId: 'wh1', categoryId: 'c1', coverDays: 4, onHand: 40, averageDailyConsumption: 10, itemCount: 3, status: 'Short' },
        { warehouseId: 'wh1', categoryId: 'c2', coverDays: null, onHand: 12, averageDailyConsumption: 0, itemCount: 1, status: 'Unknown' },
      ],
    };

    const view = toHeatmapView(heatmap, (code, name, arabicName) => `${code} ${arabicName ?? name}`, 'd');

    expect(view.rows).toEqual([{ id: 'wh1', label: 'MAIN المستودع الرئيسي' }]);
    expect(view.columns.map((c) => c.label)).toEqual(['DRG Drugs', 'CON Consumables']);
    expect(view.cells[0]).toEqual({ rowId: 'wh1', columnId: 'c1', value: 4, label: '4 d', tone: 'danger' });
    expect(view.cells[1]).toEqual({ rowId: 'wh1', columnId: 'c2', value: null, label: undefined, tone: 'neutral' });
  });
});
