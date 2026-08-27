export type InventoryAdjustmentStatus =
  | 'Draft'
  | 'Proposed'
  | 'PendingExternalApproval'
  | 'Authorized'
  | 'Posted'
  | 'Rejected'
  | 'Cancelled';

export type AdjustmentReasonCode =
  | 'COUNT_VARIANCE'
  | 'DAMAGE_FOUND'
  | 'EXPIRY_WRITE_OFF'
  | 'SYSTEM_CORRECTION'
  | 'THEFT_LOSS'
  | 'FOUND_STOCK'
  | 'REPACKAGING'
  | 'SAMPLE_CONSUMED'
  | 'OTHER';

export const ADJUSTMENT_REASON_CODES: AdjustmentReasonCode[] = [
  'COUNT_VARIANCE',
  'DAMAGE_FOUND',
  'EXPIRY_WRITE_OFF',
  'SYSTEM_CORRECTION',
  'THEFT_LOSS',
  'FOUND_STOCK',
  'REPACKAGING',
  'SAMPLE_CONSUMED',
  'OTHER',
];

export interface InventoryAdjustmentLine {
  id: string;
  itemId: string;
  itemCode: string;
  locationId: string | null;
  stockLotId: string | null;
  stockStatus: string;
  beforeQuantity: number;
  afterQuantity: number;
  differenceQuantity: number;
  reasonCode: string;
  valueImpact: number | null;
  note: string | null;
}

export interface InventoryAdjustment {
  id: string;
  number: string;
  warehouseId: string;
  status: InventoryAdjustmentStatus;
  sourceCountId: string | null;
  note: string | null;
  totalAbsoluteDifference: number;
  totalValueImpact: number;
  createdAt: string;
  postedAt: string | null;
  lines: InventoryAdjustmentLine[];
}

export interface InventoryAdjustmentSummary {
  id: string;
  number: string;
  warehouseId: string;
  status: InventoryAdjustmentStatus;
  totalAbsoluteDifference: number;
  totalValueImpact: number;
  createdAt: string;
}

export interface CreateAdjustmentLineInput {
  itemId: string;
  locationId: string | null;
  stockLotId: string | null;
  stockStatus: string;
  beforeQuantity: number;
  afterQuantity: number;
  reasonCode: string;
  valueImpact: number | null;
  note: string | null;
}

export interface CreateAdjustmentRequest {
  warehouseId: string;
  note: string | null;
  lines: CreateAdjustmentLineInput[];
}
