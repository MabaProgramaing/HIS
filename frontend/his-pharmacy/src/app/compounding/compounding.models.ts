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
  nutritionAccessRoute: NutritionAccessRoute | null;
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

export type SafetyCheckStatus = 'Pending' | 'Confirmed' | 'NotApplicable';

export type PreparationCheckDimension =
  | 'Drug'
  | 'Dose'
  | 'Patient'
  | 'Diluent'
  | 'Concentration'
  | 'CalculatedVolume';

export const PREPARATION_CHECK_DIMENSIONS: PreparationCheckDimension[] = [
  'Drug',
  'Dose',
  'Patient',
  'Diluent',
  'Concentration',
  'CalculatedVolume',
];

export interface PreparationLabValue {
  id: string;
  laboratoryResultId: string | null;
  testName: string;
  numericValue: number | null;
  textValue: string | null;
  unit: string | null;
  observedAt: string | null;
  isAbnormal: boolean;
}

export interface PreparationClinicalContext {
  id: string;
  compoundingOrderId: string;
  heightCm: number | null;
  weightKg: number | null;
  measuredAt: string | null;
  sourceVitalSignsId: string | null;
  bodySurfaceAreaM2: number | null;
  bsaFormulaItemId: string | null;
  bsaFormulaName: string | null;
  verifiedByUserId: string | null;
  verifiedByName: string | null;
  verifiedAt: string | null;
  isVerified: boolean;
  notes: string | null;
  labValues: PreparationLabValue[];
}

export interface ChartParameters {
  vitalSignsId: string | null;
  heightCm: number | null;
  weightKg: number | null;
  recordedAt: string | null;
  recentLabValues: PreparationLabValue[];
}

export interface PreparationLabValueInput {
  testName: string;
  numericValue: number | null;
  textValue: string | null;
  unit: string | null;
  observedAt: string | null;
  isAbnormal: boolean;
  laboratoryResultId: string | null;
  labTestDefinitionId: string | null;
}

export interface PreparationParametersRequest {
  heightCm: number | null;
  weightKg: number | null;
  measuredAt: string | null;
  sourceVitalSignsId: string | null;
  bodySurfaceAreaM2: number | null;
  bsaFormulaItemId: string | null;
  labValues: PreparationLabValueInput[];
  notes: string | null;
}

export interface PreparationSafetyCheck {
  id: string;
  safetyCheckItemId: string;
  safetyCheckName: string;
  status: SafetyCheckStatus;
  isMandatory: boolean;
  confirmedByUserId: string | null;
  confirmedByName: string | null;
  confirmedAt: string | null;
  notes: string | null;
}

export interface NutritionComponentProfile {
  id: string;
  nutritionComponentItemId: string;
  componentName: string;
  unitItemId: string;
  unitName: string;
  kilocaloriesPerUnit: number | null;
  milliosmolesPerUnit: number | null;
  millilitresPerUnit: number | null;
  reference: string | null;
  isActive: boolean;
}

export interface SaveNutritionProfileRequest {
  id: string | null;
  nutritionComponentItemId: string;
  unitItemId: string;
  kilocaloriesPerUnit: number | null;
  milliosmolesPerUnit: number | null;
  millilitresPerUnit: number | null;
  reference: string | null;
}

export interface NutritionComponent {
  id: string;
  nutritionComponentItemId: string;
  componentName: string;
  medicationProductId: string | null;
  productBrandName: string | null;
  amount: number;
  unitItemId: string;
  unitName: string;
  displayOrder: number;
  notes: string | null;
  hasProfile: boolean;
}

export interface NutritionCalculation {
  totalVolumeMl: number | null;
  totalKilocalories: number | null;
  totalMilliosmoles: number | null;
  osmolarityMOsmPerL: number | null;
  unconfiguredComponents: string[];
}

export interface NutritionOrder {
  compoundingOrderId: string;
  components: NutritionComponent[];
  calculation: NutritionCalculation;
}

/** Which vein a parenteral nutrition bag is destined for (spec §36; HIS-114). */
export type NutritionAccessRoute = 'Peripheral' | 'Central';

/** Which hard limit a configured row expresses. */
export type NutritionSafetyLimitType = 'Osmolarity' | 'CalciumPhosphateProduct';

export type NutritionLimitOutcome = 'WithinLimit' | 'Breached' | 'NotConfigured' | 'CannotEvaluate';

/** One hard limit's verdict on one bag. */
export interface NutritionLimitCheck {
  limitType: NutritionSafetyLimitType;
  accessRoute: NutritionAccessRoute | null;
  outcome: NutritionLimitOutcome;
  value: number | null;
  maximumValue: number | null;
  reference: string | null;
  message: string;
}

export interface NutritionSafety {
  checks: NutritionLimitCheck[];
  breaches: NutritionLimitCheck[];
  unevaluable: NutritionLimitCheck[];
  isSafe: boolean;
}

export interface NutritionComponentInput {
  nutritionComponentItemId: string;
  amount: number;
  unitItemId: string;
  medicationProductId: string | null;
  displayOrder: number;
  notes: string | null;
}
