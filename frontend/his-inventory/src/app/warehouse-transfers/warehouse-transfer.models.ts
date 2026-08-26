export type WarehouseTransferStatus = 'Completed' | 'Voided';

export interface WarehouseTransferLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  quantity: number;
}

export interface WarehouseTransfer {
  id: string;
  number: string;
  sourceWarehouseId: string;
  sourceWarehouseName: string;
  destinationWarehouseId: string;
  destinationWarehouseName: string;
  status: WarehouseTransferStatus;
  referenceNumber: string | null;
  createdAt: string;
  lines: WarehouseTransferLine[];
}

export interface WarehouseTransferSummary {
  id: string;
  number: string;
  sourceWarehouseName: string;
  destinationWarehouseName: string;
  status: WarehouseTransferStatus;
  referenceNumber: string | null;
  createdAt: string;
}

export interface CreateWarehouseTransferLineInput {
  itemId: string;
  quantity: number;
}

export interface CreateWarehouseTransferRequest {
  sourceWarehouseId: string;
  destinationWarehouseId: string;
  referenceNumber: string | null;
  lines: CreateWarehouseTransferLineInput[];
}
