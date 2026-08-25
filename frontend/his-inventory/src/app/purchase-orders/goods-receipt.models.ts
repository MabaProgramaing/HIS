export interface CreateGoodsReceiptLineInput {
  purchaseOrderLineId: string;
  quantity: number;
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
}

export interface GoodsReceipt {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  receivedAt: string;
  referenceNumber: string | null;
  lines: GoodsReceiptLine[];
}

export interface GoodsReceiptSummary {
  id: string;
  number: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  supplierName: string;
  warehouseName: string;
  receivedAt: string;
  referenceNumber: string | null;
}
