/** How far the supplying store may deviate from the product that was asked for (spec §11; HIS-076). */
export type SubstitutionAcceptability = 'AnyEquivalent' | 'SameGroupOnly' | 'ExactItemOnly';

/** How hard a supply request presses, beside the requisition's own priority. */
export type SupplyPriority = 'Routine' | 'Elevated' | 'Critical';

export type ShortageSeverity = 'Limited' | 'Critical' | 'Unavailable';

export type RequisitionPriority = 'Routine' | 'Urgent' | 'Emergency';

/**
 * One product this pharmacy should ask the main store for, with the figures behind it (spec §11).
 * The pharmacy computes the demand; Inventory owns the requisition that satisfies it.
 */
export interface ReplenishmentRecommendation {
  id: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  brandNameAr: string | null;
  medicationConceptId: string;
  medicationGenericName: string;
  inventoryItemId: string;
  itemCode: string;
  recommendationDate: string;
  quantityOnHand: number;
  reservedQuantity: number;
  availableQuantity: number;
  reorderPoint: number;
  parQuantity: number;
  safetyStock: number;
  averageDailyDispensed: number;
  coverDays: number | null;
  leadTimeDays: number | null;
  rawSuggestedQuantity: number;
  suggestedQuantity: number;
  unitsPerPackage: number;
  suggestedPackages: number;
  requiredManufacturerId: string | null;
  requiredManufacturerName: string | null;
  doseFormItemId: string | null;
  doseFormName: string | null;
  storageConditionItemId: string | null;
  storageConditionName: string | null;
  requiresColdChain: boolean;
  isControlled: boolean;
  isHighAlert: boolean;
  substitutionAcceptability: SubstitutionAcceptability;
  priority: SupplyPriority;
  medicationShortageId: string | null;
  shortageSeverity: ShortageSeverity | null;
  departmentRequisitionId: string | null;
  departmentRequisitionNumber: string | null;
  requestedAt: string | null;
  calculatedAt: string;
}

export interface CreateRequisitionRequest {
  pharmacyLocationId: string;
  recommendationIds: string[];
  supplyingWarehouseId?: string | null;
  priority?: RequisitionPriority;
  neededByDate?: string | null;
  notes?: string | null;
}
