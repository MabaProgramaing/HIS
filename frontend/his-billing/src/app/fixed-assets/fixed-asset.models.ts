export interface FixedAsset {
  id: string;
  code: string;
  name: string;
  serialNumber: string | null;
  costCenterId: string | null;
  costCenterCode: string | null;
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
}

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
}

export interface DepreciationEntry {
  id: string;
  fixedAssetId: string;
  periodEndDate: string;
  amount: number;
  journalEntryId: string;
}

export interface RunDepreciationRequest {
  fiscalPeriodId: string;
  periodEndDate: string;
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
