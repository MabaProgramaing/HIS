import { GoodsReceiptStatus, StockStatus } from '../purchase-orders/goods-receipt.models';

export type QualityInspectionLineOutcome = 'Accepted' | 'PartiallyAccepted' | 'Rejected' | 'Quarantined';

export type RejectedMaterialDisposition = 'Pending' | 'SupplierReturn' | 'Disposal' | 'ReworkAndReinspect';

export type QualityInspectionStatus = 'Draft' | 'Completed';

export interface QualityInspectionLine {
  id: string;
  goodsReceiptLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  lotNumber: string | null;
  receivedQuantity: number;
  acceptedQuantity: number;
  rejectedQuantity: number;
  damagedQuantity: number;
  missingQuantity: number;
  extraQuantity: number;
  specificationVariance: boolean;
  temperatureDeviation: boolean;
  outcome: QualityInspectionLineOutcome;
  disposition: RejectedMaterialDisposition;
  notes: string | null;
}

export interface QualityInspection {
  id: string;
  number: string;
  goodsReceiptId: string;
  goodsReceiptNumber: string;
  inspectorUserId: string;
  inspectorUserName: string | null;
  inspectedAt: string;
  status: QualityInspectionStatus;
  notes: string | null;
  totalAcceptedQuantity: number;
  totalRejectedQuantity: number;
  lines: QualityInspectionLine[];
}

export interface QualityInspectionSummary {
  id: string;
  number: string;
  goodsReceiptId: string;
  goodsReceiptNumber: string;
  inspectedAt: string;
  status: QualityInspectionStatus;
  totalAcceptedQuantity: number;
  totalRejectedQuantity: number;
}

/** A goods receipt with batches still awaiting a decision — the inspector worklist. */
export interface PendingInspection {
  goodsReceiptId: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  receivedAt: string;
  status: GoodsReceiptStatus;
  uninspectedLineCount: number;
  pendingQuantity: number;
}

/**
 * Accepted + rejected + missing must equal the batch's received quantity — the server rejects a
 * split that does not add up, so nothing is lost between receiving and inspection.
 */
export interface RecordInspectionLineInput {
  goodsReceiptLineId: string;
  acceptedQuantity: number;
  rejectedQuantity: number;
  damagedQuantity: number;
  missingQuantity: number;
  extraQuantity: number;
  specificationVariance: boolean;
  temperatureDeviation: boolean;
  disposition: RejectedMaterialDisposition;
  notes: string | null;
}

export interface RecordQualityInspectionRequest {
  goodsReceiptId: string;
  lines: RecordInspectionLineInput[];
  notes: string | null;
}

export interface SetDispositionRequest {
  disposition: RejectedMaterialDisposition;
}

// ---- Quarantine ------------------------------------------------------------------------------

export interface QuarantinedStock {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  locationId: string | null;
  locationName: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  stockStatus: StockStatus;
  quantity: number;
}

export interface ReleaseQuarantinedStockRequest {
  itemId: string;
  warehouseId: string;
  quantity: number;
  stockLotId: string | null;
  locationId: string | null;
  fromStatus: StockStatus;
  reason: string | null;
}

// ---- Supplier returns ------------------------------------------------------------------------

export type SupplierReturnReason =
  | 'QualityRejection'
  | 'WrongItem'
  | 'Damage'
  | 'DeliveryError'
  | 'UnacceptableExpiry'
  | 'Recall'
  | 'Contractual';

export type SupplierReturnStatus = 'Draft' | 'Completed' | 'Cancelled';

export interface SupplierReturnLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantity: number;
  fromStatus: StockStatus;
  stockLotId: string | null;
  lotNumber: string | null;
  locationId: string | null;
  locationName: string | null;
  unitCost: number | null;
  conditionNote: string | null;
}

export interface SupplierReturn {
  id: string;
  number: string;
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  sourceGoodsReceiptId: string | null;
  sourceGoodsReceiptNumber: string | null;
  purchaseOrderId: string | null;
  purchaseOrderNumber: string | null;
  qualityInspectionId: string | null;
  qualityInspectionNumber: string | null;
  reason: SupplierReturnReason;
  status: SupplierReturnStatus;
  referenceNumber: string | null;
  notes: string | null;
  completedAt: string | null;
  totalQuantity: number;
  totalValue: number | null;
  lines: SupplierReturnLine[];
}

export interface SupplierReturnSummary {
  id: string;
  number: string;
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  reason: SupplierReturnReason;
  status: SupplierReturnStatus;
  createdAt: string;
  completedAt: string | null;
  totalQuantity: number;
}

export interface CreateSupplierReturnLineInput {
  itemId: string;
  quantity: number;
  fromStatus: StockStatus;
  stockLotId: string | null;
  locationId: string | null;
  unitCost: number | null;
  conditionNote: string | null;
}

export interface CreateSupplierReturnRequest {
  supplierId: string;
  warehouseId: string;
  reason: SupplierReturnReason;
  lines: CreateSupplierReturnLineInput[];
  sourceGoodsReceiptId: string | null;
  purchaseOrderId: string | null;
  qualityInspectionId: string | null;
  referenceNumber: string | null;
  notes: string | null;
}

// ---- Selectable value lists ---------------------------------------------------------------------

export const REJECTED_MATERIAL_DISPOSITIONS: readonly RejectedMaterialDisposition[] = [
  'SupplierReturn',
  'Disposal',
  'ReworkAndReinspect',
];

export const SUPPLIER_RETURN_REASONS: readonly SupplierReturnReason[] = [
  'QualityRejection',
  'WrongItem',
  'Damage',
  'DeliveryError',
  'UnacceptableExpiry',
  'Recall',
  'Contractual',
];

export const SUPPLIER_RETURN_STATUSES: readonly SupplierReturnStatus[] = ['Draft', 'Completed', 'Cancelled'];
