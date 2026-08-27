export type PurchaseOrderStatus = 'Draft' | 'Submitted' | 'Approved' | 'PartiallyReceived' | 'Received' | 'Cancelled';

export type TagSeverity = 'secondary' | 'info' | 'success' | 'warn' | 'danger';

/** PrimeNG p-tag severity per purchase-order status, shared by the list and detail views. */
export const PURCHASE_ORDER_STATUS_SEVERITY: Record<PurchaseOrderStatus, TagSeverity> = {
  Draft: 'secondary',
  Submitted: 'info',
  Approved: 'info',
  PartiallyReceived: 'warn',
  Received: 'success',
  Cancelled: 'danger',
};

export interface PurchaseOrderLine {
  id: string;
  itemId: string;
  itemCode: string;
  orderedQuantity: number;
  receivedQuantity: number;
  bonusQuantity: number | null;
  unitCost: number | null;
}

export interface PurchaseOrder {
  id: string;
  number: string;
  supplierId: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  status: PurchaseOrderStatus;
  createdAt: string;
  lines: PurchaseOrderLine[];
}

export interface PurchaseOrderSummary {
  id: string;
  number: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  status: PurchaseOrderStatus;
  createdAt: string;
}

/**
 * Exactly one of orderedQuantity / orderedQuantityInCartons must be set — cartons are converted
 * server-side using the item's units-per-carton factor and rejected if the item has none defined.
 */
export interface CreatePurchaseOrderLineInput {
  itemId: string;
  orderedQuantity: number | null;
  orderedQuantityInCartons: number | null;
  bonusQuantity: number | null;
}

export interface CreatePurchaseOrderRequest {
  supplierId: string;
  warehouseId: string;
  lines: CreatePurchaseOrderLineInput[];
}

export interface UpdatePurchaseOrderRequest {
  id: string;
  supplierId: string;
  warehouseId: string;
}

/** Exactly one of orderedQuantity / orderedQuantityInCartons must be set, mirroring line creation. */
export interface PurchaseOrderLineInput {
  itemId: string;
  orderedQuantity: number | null;
  orderedQuantityInCartons: number | null;
  bonusQuantity: number | null;
}

export interface AddPurchaseOrderLineRequest extends PurchaseOrderLineInput {
  purchaseOrderId: string;
}

export interface UpdatePurchaseOrderLineRequest {
  purchaseOrderId: string;
  lineId: string;
  orderedQuantity: number | null;
  orderedQuantityInCartons: number | null;
  bonusQuantity: number | null;
}
