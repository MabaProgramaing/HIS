export type PurchaseOrderStatus = 'Draft' | 'Submitted' | 'Approved' | 'PartiallyReceived' | 'Received' | 'Cancelled';

export interface PurchaseOrderLine {
  id: string;
  itemId: string;
  itemCode: string;
  orderedQuantity: number;
  receivedQuantity: number;
}

export interface PurchaseOrder {
  id: string;
  number: string;
  supplierId: string;
  supplierName: string;
  warehouseId: string;
  warehouseName: string;
  status: PurchaseOrderStatus;
  createdAt: string;
  lines: PurchaseOrderLine[];
}

export interface PurchaseOrderSummary {
  id: string;
  number: string;
  supplierName: string;
  warehouseName: string;
  status: PurchaseOrderStatus;
  createdAt: string;
}

export interface CreatePurchaseOrderLineInput {
  itemId: string;
  orderedQuantity: number;
}

export interface CreatePurchaseOrderRequest {
  supplierId: string;
  warehouseId: string;
  lines: CreatePurchaseOrderLineInput[];
}
