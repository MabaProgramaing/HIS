export interface FixedAsset {
  id: string;
  code: string;
  name: string;
  serialNumber: string | null;
  costCenterId: string | null;
  costCenterCode: string | null;
  assetCategoryId: string | null;
  assetCategoryCode: string | null;
  assetClassId: string | null;
  assetClassCode: string | null;
  assetAccountId: string;
  assetAccountCode: string;
  accumulatedDepreciationAccountId: string;
  accumulatedDepreciationAccountCode: string;
  depreciationExpenseAccountId: string;
  depreciationExpenseAccountCode: string;
  acquisitionDate: string;
  acquisitionCost: number;
  residualValue: number;
  usefulLifeMonths: number;
  depreciationMethod: string;
  depreciationStartDate: string;
  status: 'Active' | 'Disposed';
  monthlyDepreciationAmount: number;
  accumulatedDepreciation: number;
  accumulatedImpairment: number;
  netBookValue: number;
  splitFromFixedAssetId: string | null;
  mergedIntoFixedAssetId: string | null;
  /** For units-of-production only: what the asset is expected to produce over its whole life. */
  totalExpectedUnits: number | null;
  /** What the next run would charge; null for units-of-production (it depends on the period use) and for disposed assets. */
  nextDepreciationAmount: number | null;
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}

export type DepreciationMethod = 'StraightLine' | 'DecliningBalance' | 'DoubleDecliningBalance' | 'UnitsOfProduction';

export const DEPRECIATION_METHOD_OPTIONS: { value: DepreciationMethod; label: string }[] = [
  { value: 'StraightLine', label: 'Straight-line' },
  { value: 'DecliningBalance', label: 'Declining balance (150%)' },
  { value: 'DoubleDecliningBalance', label: 'Double declining balance (200%)' },
  { value: 'UnitsOfProduction', label: 'Units of production' },
];

export interface CreateFixedAssetRequest {
  code: string;
  name: string;
  serialNumber: string | null;
  assetAccountId: string;
  accumulatedDepreciationAccountId: string;
  depreciationExpenseAccountId: string;
  acquisitionDate: string;
  acquisitionCost: number;
  residualValue: number;
  usefulLifeMonths: number;
  depreciationStartDate: string;
  depreciationMethod: DepreciationMethod;
  totalExpectedUnits: number | null;
  assetCategoryId: string | null;
  assetClassId: string | null;
}

export interface DepreciationEntry {
  id: string;
  fixedAssetId: string;
  periodEndDate: string;
  amount: number;
  journalEntryId: string;
  units: number | null;
}

export interface RunDepreciationRequest {
  fiscalPeriodId: string;
  periodEndDate: string;
  /** Required for a units-of-production asset: what it was used for in the period. */
  unitsProduced?: number | null;
}

export interface DisposeFixedAssetRequest {
  fiscalPeriodId: string;
  disposalDate: string;
  lossOnDisposalAccountId: string;
  description: string | null;
}

export interface SellFixedAssetRequest {
  fiscalPeriodId: string;
  disposalDate: string;
  saleProceeds: number;
  proceedsAccountId: string;
  gainOrLossAccountId: string;
  description: string | null;
}

export interface AssetImpairment {
  id: string;
  fixedAssetId: string;
  impairmentDate: string;
  amount: number;
  journalEntryId: string;
}

export interface RecordAssetImpairmentRequest {
  fiscalPeriodId: string;
  impairmentDate: string;
  impairmentAmount: number;
  impairmentLossAccountId: string;
  description: string | null;
}

export interface TransferFixedAssetRequest {
  costCenterId: string | null;
}

export interface RevaluationEntry {
  id: string;
  fixedAssetId: string;
  revaluationDate: string;
  amount: number;
  journalEntryId: string;
}

export interface RevalueFixedAssetRequest {
  fiscalPeriodId: string;
  revaluationDate: string;
  adjustmentAmount: number;
  revaluationAccountId: string;
  description: string | null;
}

export interface SplitFixedAssetPart {
  code: string;
  name: string;
  serialNumber: string | null;
  acquisitionCost: number;
  residualValue: number;
  usefulLifeMonths: number;
  depreciationStartDate: string;
}

export interface SplitFixedAssetRequest {
  parts: SplitFixedAssetPart[];
}

export interface MergeFixedAssetsRequest {
  sourceFixedAssetIds: string[];
  code: string;
  name: string;
  serialNumber: string | null;
  acquisitionDate: string;
  residualValue: number;
  usefulLifeMonths: number;
  depreciationStartDate: string;
}
