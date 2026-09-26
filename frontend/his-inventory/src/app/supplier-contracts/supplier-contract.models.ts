export type SupplierContractStatus = 'Draft' | 'Active' | 'Terminated';

/** Commercial standing (spec §26.1), separate from whether the supplier record is active. */
export type SupplierStanding = 'Approved' | 'Restricted' | 'Suspended' | 'Blacklisted';

export interface SupplierContractVolumeBreak {
  id: string;
  minimumQuantity: number;
  price: number;
}

export interface SupplierContractLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  contractPrice: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  minimumOrderQuantity: number | null;
  substituteItemId: string | null;
  substituteItemName: string | null;
  /** Whether this price is the one in force today. Superseded prices stay listed. */
  isInForce: boolean;
  volumeBreaks: SupplierContractVolumeBreak[];
}

export interface SupplierContract {
  id: string;
  contractNumber: string;
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  currencyCode: string;
  effectiveFrom: string;
  effectiveTo: string | null;
  status: SupplierContractStatus;
  /**
   * Whether the contract may be priced against today. Distinct from status: a contract can be
   * Active and still not apply, because its effective window has passed (spec §27.3).
   */
  isActiveToday: boolean;
  paymentTerms: string | null;
  deliveryTerms: string | null;
  facilityWarehouseId: string | null;
  facilityWarehouseName: string | null;
  notes: string | null;
  terminationReason: string | null;
  lineCount: number;
  createdAt: string;
}

export interface SupplierContractDetail {
  header: SupplierContract;
  lines: SupplierContractLine[];
}

/** A purchase order line priced away from its contract (spec §27.3). Flagged, never blocked. */
export interface PriceVarianceLine {
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  purchaseOrderLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  supplierId: string;
  supplierName: string;
  contractId: string;
  contractNumber: string;
  contractPrice: number;
  orderedPrice: number;
  /** Positive means the order paid over the contract. */
  variancePercent: number;
  orderedQuantity: number;
  createdAt: string;
}

export interface CreateSupplierContractRequest {
  contractNumber: string;
  supplierId: string;
  currencyCode: string;
  effectiveFrom: string;
  effectiveTo?: string | null;
  paymentTerms?: string | null;
  deliveryTerms?: string | null;
  facilityWarehouseId?: string | null;
  notes?: string | null;
}

export interface AddSupplierContractLineRequest {
  itemId: string;
  contractPrice: number;
  effectiveFrom: string;
  effectiveTo?: string | null;
  minimumOrderQuantity?: number | null;
}

export interface RepriceRequest {
  itemId: string;
  newPrice: number;
  effectiveFrom: string;
}
