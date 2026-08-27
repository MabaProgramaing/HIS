export interface Supplier {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
  isActive: boolean;
}

export interface CreateSupplierRequest {
  code: string;
  name: string;
  arabicName?: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
}

export interface UpdateSupplierRequest {
  id: string;
  name: string;
  arabicName?: string | null;
  contactEmail: string | null;
  contactPhone: string | null;
}

export interface DeliveryTimeliness {
  hasSufficientData: boolean;
  averageDaysToDeliver: number | null;
  score: number | null;
  completedDeliveryCount: number;
}

export interface FulfillmentCompleteness {
  hasSufficientData: boolean;
  fulfillmentPercent: number | null;
  totalOrderedQuantity: number;
  totalReceivedQuantity: number;
}

export interface PriceConsistency {
  hasSufficientData: boolean;
  score: number | null;
  itemsWithMultiplePricePoints: number;
  itemsConsidered: number;
}

/**
 * Computed live from purchase order / goods receipt history, not stored -- there is no persisted
 * SupplierEvaluation entity in this system (see docs/frontend/his-inventory/doc.md Phase 9 entry for
 * why). Each criterion carries its own HasSufficientData flag rather than a fabricated score when
 * there isn't enough history to compute it, and a supplier with no completed activity at all shows
 * null everywhere instead of a misleadingly bad 0.
 */
export interface SupplierScorecard {
  supplierId: string;
  supplierCode: string;
  supplierName: string;
  supplierArabicName: string | null;
  hasAnyCompletedActivity: boolean;
  deliveryTimeliness: DeliveryTimeliness;
  fulfillmentCompleteness: FulfillmentCompleteness;
  priceConsistency: PriceConsistency;
  overallScore: number | null;
}
