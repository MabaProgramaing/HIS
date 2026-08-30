/**
 * One KPI with its basis attached. `value` is null when nothing was measured — a dash is more
 * truthful than a zero, and the numerator/denominator let a reader judge whether the ratio is worth
 * anything at all.
 */
export interface InventoryKpi {
  key: string;
  value: number | null;
  unit: string;
  numerator: number | null;
  denominator: number | null;
  higherIsBetter: boolean;
}

export interface ExpiryWriteOff {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantityWrittenOff: number;
  estimatedValue: number | null;
}

export interface SlowMovingItem {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantityOnHand: number;
  quantityIssuedInPeriod: number;
  /** Null when nothing was issued at all — the worst case, not an unknown. */
  daysOfStock: number | null;
}

export interface InventoryKpiReport {
  periodStart: string;
  periodEnd: string;
  kpis: InventoryKpi[];
  topExpiryWriteOffs: ExpiryWriteOff[];
  slowMovingItems: SlowMovingItem[];
}

export interface KpiFilters {
  periodStart: string;
  periodEnd: string;
  warehouseId?: string | null;
  topCount?: number;
}
