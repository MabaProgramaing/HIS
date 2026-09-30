import { StockCoverStatus } from './shortage.models';

export type CoverTone = 'success' | 'warn' | 'danger' | 'secondary';

/** The traffic light Inventory computed: green when covered, amber when tight, red when short; grey when nobody can say. */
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

/** Sort value for the cover column: shortest first; a row with nothing running out (no figure) last. */
export function coverSortValue(coverDays: number | null): number {
  return coverDays === null ? Number.MAX_SAFE_INTEGER : coverDays;
}
