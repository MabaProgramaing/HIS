import { StockCover } from './replenishment.models';
import { coverKey, coverSortValue, coverTone, indexCover } from './stock-cover';

function cover(overrides: Partial<StockCover> = {}): StockCover {
  return {
    itemId: 'item',
    warehouseId: 'wh',
    onHand: 15,
    averageDailyConsumption: 1,
    coverDays: 15,
    supplierLeadTimeDays: 9,
    status: 'Tight',
    ...overrides,
  };
}

describe('stock cover helpers', () => {
  it('maps the status onto the traffic light', () => {
    expect(coverTone('Covered')).toBe('success');
    expect(coverTone('Tight')).toBe('warn');
    expect(coverTone('Short')).toBe('danger');
    expect(coverTone('Unknown')).toBe('secondary');
    expect(coverTone(undefined)).toBe('secondary');
  });

  it('indexes rows by item and warehouse', () => {
    const rows = [cover(), cover({ warehouseId: 'other', coverDays: 3, status: 'Short' })];
    const index = indexCover(rows);

    expect(index.get(coverKey('item', 'wh'))?.coverDays).toBe(15);
    expect(index.get(coverKey('item', 'other'))?.status).toBe('Short');
    expect(index.get(coverKey('item', 'missing'))).toBeUndefined();
  });

  it('sorts the shortest cover first and rows with nothing running out last', () => {
    const values = [
      coverSortValue(cover({ coverDays: null, status: 'Covered' })),
      coverSortValue(cover({ coverDays: 40 })),
      coverSortValue(undefined),
      coverSortValue(cover({ coverDays: 2, status: 'Short' })),
    ];

    expect([...values].sort((a, b) => a - b)).toEqual([2, 40, values[0], values[2]]);
    expect(values[0]).toBeLessThan(values[2]);
  });
});
