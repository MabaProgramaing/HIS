export type PickingStrategy = 'Fefo' | 'Fifo' | 'SpecificLot';

export type LotIneligibilityReason =
  | 'Expired'
  | 'RecallBlocked'
  | 'BelowMinimumShelfLife'
  | 'NotAvailableStatus';

export interface PickingStrategyPolicy {
  id: string;
  itemCategoryId: string | null;
  itemCategoryName: string | null;
  itemCategoryArabicName: string | null;
  warehouseId: string | null;
  warehouseName: string | null;
  warehouseArabicName: string | null;
  facilityId: string | null;
  strategy: PickingStrategy;
  minimumShelfLifeDays: number | null;
  blockBelowMinimumShelfLife: boolean;
  isActive: boolean;
  notes: string | null;
  /** How narrowly the policy is scoped; the highest wins when several match. */
  specificity: number;
}

export interface SuggestedPickLot {
  rank: number;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  receivedAt: string;
  locationId: string | null;
  availableQuantity: number;
  remainingShelfLifeDays: number | null;
  belowMinimumShelfLife: boolean;
}

export interface IneligibleLot {
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  availableQuantity: number;
  reason: LotIneligibilityReason;
}

export interface PickLotSuggestion {
  strategy: PickingStrategy;
  minimumShelfLifeDays: number | null;
  blockBelowMinimumShelfLife: boolean;
  requestedQuantity: number;
  coveredQuantity: number;
  isShort: boolean;
  lots: SuggestedPickLot[];
  ineligible: IneligibleLot[];
}

export interface CreatePickingStrategyPolicyRequest {
  strategy: PickingStrategy;
  itemCategoryId: string | null;
  warehouseId: string | null;
  facilityId: string | null;
  minimumShelfLifeDays: number | null;
  blockBelowMinimumShelfLife: boolean;
  notes: string | null;
}

export interface UpdatePickingStrategyPolicyRequest {
  strategy: PickingStrategy;
  minimumShelfLifeDays: number | null;
  blockBelowMinimumShelfLife: boolean;
  notes: string | null;
}

export const PICKING_STRATEGIES: readonly PickingStrategy[] = ['Fefo', 'Fifo', 'SpecificLot'];
