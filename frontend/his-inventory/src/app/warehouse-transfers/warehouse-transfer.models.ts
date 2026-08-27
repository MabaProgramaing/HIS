export type WarehouseTransferStatus = 'Completed' | 'Voided';

export interface WarehouseTransferLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantity: number;
}

export interface WarehouseTransfer {
  id: string;
  number: string;
  sourceWarehouseId: string;
  sourceWarehouseName: string;
  sourceWarehouseArabicName: string | null;
  destinationWarehouseId: string;
  destinationWarehouseName: string;
  destinationWarehouseArabicName: string | null;
  status: WarehouseTransferStatus;
  referenceNumber: string | null;
  createdAt: string;
  lines: WarehouseTransferLine[];
}

export interface WarehouseTransferSummary {
  id: string;
  number: string;
  sourceWarehouseName: string;
  sourceWarehouseArabicName: string | null;
  destinationWarehouseName: string;
  destinationWarehouseArabicName: string | null;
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
