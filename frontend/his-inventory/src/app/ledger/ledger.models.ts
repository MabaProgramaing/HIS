export type InventoryTransactionType = 'OpeningBalance' | 'Receipt' | 'Issue' | 'PositiveAdjustment' | 'NegativeAdjustment';

export interface InventoryTransaction {
  id: string;
  type: InventoryTransactionType;
  itemId: string;
  itemCode: string;
  warehouseId: string;
  warehouseCode: string;
  locationId: string | null;
  quantity: number;
  referenceNumber: string | null;
  reasonCode: string | null;
  reversalOfTransactionId: string | null;
  createdAt: string;
  createdBy: string | null;
}

export interface StockBalance {
  itemId: string;
  warehouseId: string;
  quantityOnHand: number;
}

export interface StockOverviewLine {
  itemId: string;
  itemCode: string;
  itemName: string;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  quantityOnHand: number;
}

export interface PostInventoryTransactionRequest {
  type: InventoryTransactionType;
  itemId: string;
  warehouseId: string;
  quantity: number;
  locationId: string | null;
  referenceNumber: string | null;
  reasonCode: string | null;
}
