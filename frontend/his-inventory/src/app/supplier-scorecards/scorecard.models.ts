/**
 * A supplier's measured performance. Every ratio is nullable on purpose: "no deliveries" and "no
 * deliveries on time" look identical as a number and mean opposite things.
 */
export interface SupplierScorecard {
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  supplierArabicName: string | null;
  ordersPlaced: number;
  ordersReceived: number;
  deliveriesOnTime: number;
  deliveriesLate: number;
  onTimeDeliveryPercent: number | null;
  averageDelayDays: number | null;
  quantityOrdered: number;
  quantityReceived: number;
  fillRatePercent: number | null;
  quantityInspected: number;
  quantityRejected: number;
  qualityAcceptancePercent: number | null;
  receiptsWithDiscrepancies: number;
  coldChainFailures: number;
  openSupplierReturns: number;
  overallScore: number | null;
  grade: string | null;
}

export interface SupplierScorecardReport {
  periodStart: string;
  periodEnd: string;
  suppliersRated: number;
  suppliersUnrated: number;
  scorecards: SupplierScorecard[];
}

export interface ScorecardFilters {
  periodStart: string;
  periodEnd: string;
  supplierId?: string | null;
  onTimeWeight?: number;
  qualityWeight?: number;
  fillRateWeight?: number;
}
