// ---- Procurement wizard (HIS-068) ----------------------------------------------------------

export interface SupplierCatalogueHint {
  itemId: string;
  leadTimeDays: number | null;
  lastPrice: number | null;
  currency: string | null;
  lastPriceEffectiveDate: string | null;
  minimumOrderQuantity: number | null;
  isPreferred: boolean;
}

export interface SupplierHint {
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  onTimeDeliveryPercent: number | null;
  fillRatePercent: number | null;
  qualityAcceptancePercent: number | null;
  overallScore: number | null;
  grade: string | null;
  ordersReceived: number;
  catalogue: SupplierCatalogueHint[];
}

export interface QuoteSupplierColumn {
  supplierId: string;
  supplierName: string;
  quotationId: string;
  quotationNumber: string;
  currency: string;
  leadTimeDays: number | null;
  isExpired: boolean;
  isStaleVersion: boolean;
  priorReceiptCount: number;
  onTimeDeliveryPercent: number | null;
  fillRatePercent: number | null;
  grade: string | null;
  quotedTotal: number;
}

export interface QuoteCell {
  supplierId: string;
  quotationId: string;
  quotationLineId: string;
  unitPrice: number | null;
  lineTotal: number | null;
  isAvailable: boolean;
  awardState: string;
  isBestPrice: boolean;
  lastPrice: number | null;
  lastPriceEffectiveDate: string | null;
  changeFromLastPricePercent: number | null;
  minimumOrderQuantity: number | null;
  meetsMinimumOrder: boolean;
}

export interface QuoteRow {
  rfqLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  quantity: number;
  recommendedSupplierId: string | null;
  cells: QuoteCell[];
}

export interface QuoteComparison {
  rfqId: string;
  rfqNumber: string;
  rfqVersion: number;
  rfqStatus: string;
  suppliers: QuoteSupplierColumn[];
  rows: QuoteRow[];
  scorecardUnavailable: boolean;
}

/** A line the buyer is sourcing: what, how much, and where it came from. */
export interface WizardLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  quantity: number;
  uomId: string;
  sourceRequisitionLineId: string | null;
}

export type WizardStep = 'lines' | 'suppliers' | 'send' | 'compare' | 'order';

export const WIZARD_STEPS: readonly WizardStep[] = ['lines', 'suppliers', 'send', 'compare', 'order'];
