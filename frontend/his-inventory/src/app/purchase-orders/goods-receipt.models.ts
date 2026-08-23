export interface CreateGoodsReceiptLineInput {
  purchaseOrderLineId: string;
  quantity: number;
}

export interface CreateGoodsReceiptRequest {
  purchaseOrderId: string;
  referenceNumber: string | null;
  lines: CreateGoodsReceiptLineInput[];
}
