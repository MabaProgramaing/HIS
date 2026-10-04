export type LandedCostAllocationBasis = 'Quantity' | 'Weight' | 'Value' | 'Volume' | 'Custom';
export type LandedCostAllocationStatus = 'Draft' | 'Posted' | 'Cancelled' | 'Reversed';
export type LandedCostChargeType = 'Shipping' | 'Customs' | 'Insurance' | 'HandlingFee' | 'ServiceFee';
export type LandedCostPayee = 'GoodsSupplier' | 'ThirdParty';
export type LandedCostTreatment = 'InventoryCost' | 'Expense';

export interface LandedCostShare {
  chargeId: string;
  chargeLineNumber: number;
  amount: number;
}

export interface LandedCostLine {
  id: string;
  goodsReceiptId: string;
  goodsReceiptNumber: string;
  goodsReceiptLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  quantity: number;
  unitCost: number;
  receiptValue: number;
  weightKg: number | null;
  volumeCubicMetres: number | null;
  customFactor: number | null;
  allocatedAmount: number;
  allocatedPerUnit: number;
  landedUnitCost: number;
  capitalizedAmount: number | null;
  consumedAmount: number | null;
  shares: LandedCostShare[];
}

export interface LandedCostCharge {
  id: string;
  lineNumber: number;
  chargeType: LandedCostChargeType;
  treatment: LandedCostTreatment;
  allocationBasis: LandedCostAllocationBasis;
  payee: LandedCostPayee;
  supplierId: string | null;
  supplierName: string | null;
  reference: string | null;
  amount: number;
  taxCodeId: string | null;
  taxCode: string | null;
  taxRate: number;
  taxAmount: number;
  isTaxRecoverable: boolean;
  costAmount: number;
  expenseAccountId: string | null;
}

export interface LandedCostAllocation {
  id: string;
  number: string;
  allocationDate: string;
  description: string | null;
  status: LandedCostAllocationStatus;
  journalEntryId: string | null;
  postedAt: string | null;
  chargeTotal: number;
  taxTotal: number;
  costTotal: number;
  inventoryCostTotal: number;
  expenseTotal: number;
  charges: LandedCostCharge[];
  lines: LandedCostLine[];
}

export interface LandedCostAllocationSummary {
  id: string;
  number: string;
  allocationDate: string;
  description: string | null;
  status: LandedCostAllocationStatus;
  goodsReceiptNumbers: string[];
  lineCount: number;
  chargeCount: number;
  costTotal: number;
  inventoryCostTotal: number;
  expenseTotal: number;
  postedAt: string | null;
}

export interface LandedCostReceiptLineCandidate {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantity: number;
  unitCost: number | null;
  landedCostPerUnit: number;
  lotNumber: string | null;
}

export interface LandedCostReceiptCandidate {
  id: string;
  number: string;
  receivedAt: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  lines: LandedCostReceiptLineCandidate[];
}

export interface LandedCostReceiptLineInput {
  goodsReceiptLineId: string;
  weightKg: number | null;
  volumeCubicMetres: number | null;
  customFactor: number | null;
}

export interface LandedCostChargeInput {
  chargeType: LandedCostChargeType;
  treatment: LandedCostTreatment;
  allocationBasis: LandedCostAllocationBasis;
  payee: LandedCostPayee;
  amount: number;
  supplierId: string | null;
  reference: string | null;
  taxCodeId: string | null;
  isTaxRecoverable: boolean;
  expenseAccountId: string | null;
}

export interface LandedCostDraftRequest {
  allocationDate: string;
  description: string | null;
  receiptLines: LandedCostReceiptLineInput[];
  charges: LandedCostChargeInput[];
  /** The group company it belongs to; null in a single-company setup. */
  companyId: string | null;
}
