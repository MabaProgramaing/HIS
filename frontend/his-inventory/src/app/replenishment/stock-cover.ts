import { StockCover, StockCoverStatus } from './replenishment.models';

export type CoverTone = 'success' | 'warn' | 'danger' | 'secondary';

/** The traffic light: green when covered, amber when tight, red when short; grey when nobody can say. */
export function coverTone(status: StockCoverStatus | null | undefined): CoverTone {
  switch (status) {
    case 'Covered':
      return 'success';
    case 'Tight':
      return 'warn';
    case 'Short':
      return 'danger';
    default:
      return 'secondary';
  }
}

/** Key for the per-row lookup: one cover figure per item and warehouse. */
export function coverKey(itemId: string, warehouseId: string): string {
  return `${itemId}|${warehouseId}`;
}

export function indexCover(rows: readonly StockCover[]): Map<string, StockCover> {
  return new Map(rows.map((row) => [coverKey(row.itemId, row.warehouseId), row]));
}

/**
 * Sort value for a cover column: shortest cover first, no-consumption rows (nothing running out) last,
 * unknown rows before them so what needs a look is never buried.
 */
export function coverSortValue(cover: StockCover | undefined): number {
  if (!cover) return Number.MAX_SAFE_INTEGER;
  if (cover.coverDays === null) return Number.MAX_SAFE_INTEGER - 1;
  return cover.coverDays;
}
