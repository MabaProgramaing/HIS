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
  /** Where the line was counted; set on lines an RFID seed added, null on a warehouse-wide sheet. */
  locationId: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  stockSerialId: string | null;
  serialNumber: string | null;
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

export interface SeedCycleCountFromRfidReadsRequest {
  locationId: string | null;
  from: string;
  to: string;
}

export type RfidSeedExceptionReason = 'UnknownTag' | 'UnboundTag' | 'RetiredTag';

export interface RfidSeedException {
  epc: string;
  reason: RfidSeedExceptionReason;
  readCount: number;
  lastReadAt: string;
}

export interface RfidSeedResult {
  readsInWindow: number;
  tagsMatched: number;
  linesUpdated: number;
  linesAdded: number;
  exceptions: RfidSeedException[];
}
