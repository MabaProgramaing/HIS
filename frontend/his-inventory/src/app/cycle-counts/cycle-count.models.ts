export type CycleCountStatus = 'Planned' | 'InProgress' | 'Completed' | 'Cancelled';

export interface CycleCountLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  expectedQuantity: number;
  countedQuantity: number | null;
  variance: number | null;
}

export interface CycleCount {
  id: string;
  number: string;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  scheduledDate: string;
  status: CycleCountStatus;
  notes: string | null;
  createdAt: string;
  lines: CycleCountLine[];
}

export interface CycleCountSummary {
  id: string;
  number: string;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  scheduledDate: string;
  status: CycleCountStatus;
  lineCount: number;
  createdAt: string;
}

export interface CreateCycleCountRequest {
  warehouseId: string;
  scheduledDate: string;
  notes: string | null;
  itemIds: string[] | null;
}

export interface RecordCycleCountLineInput {
  lineId: string;
  countedQuantity: number;
}
