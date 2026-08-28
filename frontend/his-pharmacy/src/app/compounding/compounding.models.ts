export type CompoundingType =
  | 'NonSterile'
  | 'Sterile'
  | 'IvAdmixture'
  | 'Hazardous'
  | 'ParenteralNutrition'
  | 'Repackaging';

export type FormulaVersionStatus = 'Draft' | 'Published' | 'Retired';

export type CompoundingOrderStatus = 'Requested' | 'InPreparation' | 'Completed' | 'Cancelled';

export type PreparationStatus = 'AwaitingCheck' | 'Released' | 'Rejected' | 'Quarantined' | 'Destroyed';

export interface FormulaIngredient {
  id: string;
  medicationConceptId: string;
  medicationName: string;
  quantity: number;
  unitOfMeasureId: string | null;
  unitName: string | null;
  isBaseSolution: boolean;
  displayOrder: number;
  notes: string | null;
}

export interface FormulaVersion {
  id: string;
  compoundingFormulaId: string;
  version: number;
  status: FormulaVersionStatus;
  procedure: string;
  expectedYield: number;
  yieldTolerancePercent: number | null;
  packaging: string | null;
  storageConditionItemId: string | null;
  storageConditionName: string | null;
  beyondUseHours: number | null;
  stabilityReference: string | null;
  equipmentNotes: string | null;
  publishedByUserId: string | null;
  publishedByName: string | null;
  publishedAt: string | null;
  retiredAt: string | null;
  ingredients: FormulaIngredient[];
}

export interface CompoundingFormula {
  id: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  compoundingType: CompoundingType;
  requiresSterileFacility: boolean;
  isHazardous: boolean;
  producedMedicationConceptId: string | null;
  producedMedicationName: string | null;
  yieldUnitOfMeasureId: string | null;
  yieldUnitName: string | null;
  isActive: boolean;
  publishedVersion: number | null;
  versions: FormulaVersion[];
}

export interface SaveFormulaRequest {
  id: string | null;
  code: string;
  nameEn: string;
  nameAr: string | null;
  compoundingType: CompoundingType;
  producedMedicationConceptId: string | null;
  yieldUnitOfMeasureId: string | null;
}

export interface FormulaIngredientInput {
  medicationConceptId: string;
  quantity: number;
  unitOfMeasureId: string | null;
  isBaseSolution: boolean;
  displayOrder: number;
  notes: string | null;
}

export interface SaveFormulaVersionRequest {
  compoundingFormulaId: string;
  versionId: string | null;
  procedure: string;
  expectedYield: number;
  yieldTolerancePercent: number | null;
  packaging: string | null;
  storageConditionItemId: string | null;
  beyondUseHours: number | null;
  stabilityReference: string | null;
  equipmentNotes: string | null;
  ingredients: FormulaIngredientInput[];
}

export interface CompoundingOrder {
  id: string;
  number: string;
  compoundingFormulaVersionId: string;
  compoundingFormulaId: string;
  formulaCode: string;
  formulaName: string;
  compoundingType: CompoundingType;
  formulaVersion: number;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  patientId: string | null;
  patientName: string | null;
  patientMrn: string | null;
  encounterId: string | null;
  pharmacyOrderId: string | null;
  requestedQuantity: number;
  status: CompoundingOrderStatus;
  requestedByUserId: string;
  requestedByName: string;
  requestedAt: string;
  requiredBy: string | null;
  isOverdue: boolean;
  notes: string | null;
}

export interface CreateCompoundingOrderRequest {
  compoundingFormulaVersionId: string;
  pharmacyLocationId: string;
  requestedQuantity: number;
  patientId: string | null;
  encounterId: string | null;
  pharmacyOrderId: string | null;
  requiredBy: string | null;
  notes: string | null;
}

export interface IngredientUse {
  id: string;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productBrandName: string;
  quantity: number;
  plannedQuantity: number | null;
  quantityDeviation: number | null;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  inventoryTransactionId: string | null;
}

export interface CompoundedPreparation {
  id: string;
  batchNumber: string;
  compoundingOrderId: string;
  compoundingOrderNumber: string;
  compoundingFormulaVersionId: string;
  formulaName: string;
  formulaVersion: number;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  patientId: string | null;
  patientName: string | null;
  status: PreparationStatus;
  preparedByUserId: string;
  preparedByName: string;
  preparedAt: string;
  actualYield: number;
  expectedYield: number;
  yieldVariance: number;
  isYieldWithinTolerance: boolean;
  checkedByUserId: string | null;
  checkedByName: string | null;
  checkedAt: string | null;
  beyondUseDate: string | null;
  isDispensable: boolean;
  workAreaReference: string | null;
  rejectionReasonItemId: string | null;
  rejectionReasonName: string | null;
  rejectionNotes: string | null;
  notes: string | null;
  ingredients: IngredientUse[];
}

export interface PreparationIngredientInput {
  medicationProductId: string;
  quantity: number;
  stockLotId: string | null;
}

export interface RecordPreparationRequest {
  compoundingOrderId: string;
  actualYield: number;
  ingredients: PreparationIngredientInput[];
  workAreaReference: string | null;
  yieldVarianceAcknowledged: boolean;
  notes: string | null;
}
