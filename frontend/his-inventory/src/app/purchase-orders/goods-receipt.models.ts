/**
 * Exactly one of quantity / quantityInCartons must be set — cartons are converted server-side
 * using the item's units-per-carton factor and rejected if the item has none defined.
 */
export interface CreateGoodsReceiptLineInput {
  purchaseOrderLineId: string;
  quantity: number | null;
  quantityInCartons: number | null;
  bonusQuantity: number | null;
  lotNumber: string | null;
  expiryDate: string | null;
}

export interface CreateGoodsReceiptRequest {
  purchaseOrderId: string;
  referenceNumber: string | null;
  lines: CreateGoodsReceiptLineInput[];
}

export interface GoodsReceiptLine {
  id: string;
  purchaseOrderLineId: string;
  itemId: string;
  itemCode: string;
  quantity: number;
  bonusQuantity: number | null;
  unitCost: number | null;
}

export type GoodsReceiptStatus = 'Posted' | 'Voided';

export interface GoodsReceipt {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  receivedAt: string;
  referenceNumber: string | null;
  status: GoodsReceiptStatus;
  lines: GoodsReceiptLine[];
}

export interface GoodsReceiptSummary {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  supplierArabicName: string | null;
  warehouseName: string;
  warehouseArabicName: string | null;
  receivedAt: string;
  referenceNumber: string | null;
  status: GoodsReceiptStatus;
}
