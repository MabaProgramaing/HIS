/** Under VMI the supplier also watches the levels and tops them up unasked. */
export type ConsignmentModel = 'Consignment' | 'VendorManagedInventory';

export type ConsignmentAgreementStatus = 'Draft' | 'Active' | 'Suspended' | 'Expired' | 'Terminated';

export type ConsumedConsignmentStatus = 'PendingSettlement' | 'Invoiced' | 'Settled' | 'Disputed';

export interface ConsignmentAgreement {
  id: string;
  number: string;
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  model: ConsignmentModel;
  status: ConsignmentAgreementStatus;
  externalReference: string | null;
  effectiveFrom: string;
  effectiveTo: string | null;
  settlementDays: number | null;
  notes: string | null;
  lineCount: number;
  createdAt: string;
}

export interface ConsignmentAgreementLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  unitPrice: number;
  currencyCode: string;
  targetQuantity: number | null;
  reorderPoint: number | null;
  /** How much of the supplier's stock we are holding right now. */
  quantityOnShelf: number;
}

export interface ConsignmentConsumption {
  id: string;
  consignmentAgreementId: string;
  agreementNumber: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  stockLotId: string | null;
  lotNumber: string | null;
  quantity: number;
  unitPrice: number;
  currencyCode: string;
  totalValue: number;
  status: ConsumedConsignmentStatus;
  consumedAt: string;
  supplierInvoiceReference: string | null;
  settledAt: string | null;
  disputeReason: string | null;
}

export interface ConsignmentReplenishment {
  consignmentAgreementId: string;
  agreementNumber: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  quantityOnShelf: number;
  reorderPoint: number | null;
  targetQuantity: number | null;
  suggestedQuantity: number;
}

export interface CreateConsignmentAgreementRequest {
  supplierId: string;
  warehouseId: string;
  model: ConsignmentModel;
  effectiveFrom: string;
  effectiveTo: string | null;
  externalReference: string | null;
  settlementDays: number | null;
  notes: string | null;
}

export interface AddConsignmentLineRequest {
  itemId: string;
  unitPrice: number;
  currencyCode: string;
  targetQuantity: number | null;
  reorderPoint: number | null;
}

export const CONSIGNMENT_MODELS: readonly ConsignmentModel[] = ['Consignment', 'VendorManagedInventory'];

export const CONSIGNMENT_STATUSES: readonly ConsignmentAgreementStatus[] = [
  'Draft',
  'Active',
  'Suspended',
  'Expired',
  'Terminated',
];

export const CONSUMPTION_STATUSES: readonly ConsumedConsignmentStatus[] = [
  'PendingSettlement',
  'Invoiced',
  'Settled',
  'Disputed',
];
