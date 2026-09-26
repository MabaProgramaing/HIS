export interface StockQuantities {
  available: number;
  reserved: number;
  quarantined: number;
  damaged: number;
  expired: number;
  inTransit: number;
}

export interface EligibleLotAvailability {
  stockLotId: string;
  lotNumber: string;
  expiryDate: string | null;
  manufacturerId: string | null;
  manufacturerName: string | null;
  availableQuantity: number;
  availableDispensingUnits: number;
  isFefoSuggestion: boolean;
  isNearExpiry: boolean;
}

export interface AlternativeLocationAvailability {
  pharmacyLocationId: string;
  locationCode: string;
  locationNameEn: string;
  locationNameAr: string | null;
  warehouseId: string;
  availableQuantity: number;
  availableDispensingUnits: number;
}

/** A hold placed for a pharmacy order (HIS-074): who the Reserved figure is for. */
export interface ReservedForOrder {
  reservationId: string;
  reservationNumber: string;
  pharmacyOrderId: string;
  patientName: string | null;
  medicationDisplay: string | null;
  remainingQuantity: number;
  lotNumber: string | null;
  expiresAt: string | null;
}

export interface ProductAvailability {
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  brandNameAr: string | null;
  medicationConceptId: string;
  medicationCode: string;
  medicationGenericName: string;
  inventoryItemId: string;
  inventoryItemCode: string;
  stockUnitOfMeasureId: string;
  stockUnitName: string;
  dispensingUnitOfMeasureId: string | null;
  dispensingUnitName: string | null;
  quantities: StockQuantities;
  availableDispensingUnits: number;
  isPreferred: boolean;
  eligibleLots: EligibleLotAvailability[];
  alternativeLocations: AlternativeLocationAvailability[];
  reservedForOrders: ReservedForOrder[];
}

/** Availability of a medication at one pharmacy location, straight from Inventory (spec §8.1). */
export interface PharmacyAvailability {
  pharmacyLocationId: string;
  locationCode: string;
  locationNameEn: string;
  warehouseId: string;
  asOf: string;
  products: ProductAvailability[];
}

export type PharmacyWorklistKind = 'LowStock' | 'NearExpiry' | 'StockOut';

/** The route segment for each worklist. */
export const WORKLIST_ROUTES: Record<PharmacyWorklistKind, string> = {
  LowStock: 'low-stock',
  NearExpiry: 'near-expiry',
  StockOut: 'stock-out',
};

export interface PharmacyWorklistItem {
  id: string;
  kind: PharmacyWorklistKind;
  pharmacyLocationId: string;
  locationCode: string;
  locationNameEn: string;
  locationNameAr: string | null;
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  brandNameAr: string | null;
  medicationConceptId: string;
  medicationCode: string;
  medicationGenericName: string;
  medicationGenericNameAr: string | null;
  inventoryItemId: string;
  stockUnitName: string;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  daysToExpiry: number | null;
  availableQuantity: number;
  thresholdQuantity: number | null;
  openDemandCount: number;
  openDemandQuantity: number;
  detectedAt: string;
  lastEvaluatedAt: string;
  resolvedAt: string | null;
}

export interface PharmacyWorklistCounts {
  lowStock: number;
  nearExpiry: number;
  stockOut: number;
}
