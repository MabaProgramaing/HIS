/** Par levels need someone to read a report; kanban needs nobody to read anything. */
export type ReplenishmentMethod = 'ParLevel' | 'TwoBinKanban';

export type KanbanBinState = 'InUse' | 'Empty' | 'Replenishing';

export interface StockParLevel {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseCode: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  locationId: string | null;
  method: ReplenishmentMethod;
  reorderPoint: number;
  parQuantity: number;
  safetyStock: number | null;
  isActive: boolean;
  notes: string | null;
  lastReviewedAt: string | null;
  quantityOnHand: number;
  isBreached: boolean;
  suggestedQuantity: number;
}

export interface KanbanBin {
  id: string;
  stockParLevelId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  locationId: string | null;
  binCode: string;
  binQuantity: number;
  state: KanbanBinState;
  emptiedAt: string | null;
  replenishmentRequestedAt: string | null;
  replenishmentRequisitionId: string | null;
  lastRefilledAt: string | null;
}

export interface CreateParLevelRequest {
  itemId: string;
  warehouseId: string;
  reorderPoint: number;
  parQuantity: number;
  method: ReplenishmentMethod;
  locationId: string | null;
  safetyStock: number | null;
  notes: string | null;
}

export interface UpdateParLevelRequest {
  reorderPoint: number;
  parQuantity: number;
  safetyStock: number | null;
  notes: string | null;
}

export interface CreateKanbanBinRequest {
  stockParLevelId: string;
  binCode: string;
  binQuantity: number;
}

export const REPLENISHMENT_METHODS: readonly ReplenishmentMethod[] = ['ParLevel', 'TwoBinKanban'];

export const KANBAN_BIN_STATES: readonly KanbanBinState[] = ['InUse', 'Empty', 'Replenishing'];

export type ReplenishmentSuggestionStatus = 'Suggested' | 'Accepted' | 'Overridden' | 'Dismissed';

export type ReplenishmentAction = 'PurchaseRequisition' | 'InternalTransfer';

/**
 * A recommendation together with the arithmetic behind it. The inputs are not decoration: spec §19.3
 * requires the recommendation to be transparent enough for a planner to judge, and an override to
 * preserve the original number and the reason it was changed.
 */
export interface ReplenishmentSuggestion {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  action: ReplenishmentAction;
  status: ReplenishmentSuggestionStatus;
  suggestedQuantity: number;
  overriddenQuantity: number | null;
  effectiveQuantity: number;
  overrideReason: string | null;
  quantityOnHand: number;
  reorderPoint: number;
  parQuantity: number;
  safetyStock: number;
  averageDailyConsumption: number;
  consumptionWindowDays: number;
  leadTimeDays: number | null;
  onOrderQuantity: number;
  reservedQuantity: number;
  leadTimeDemand: number;
  resultingRequisitionId: string | null;
  calculatedAt: string;
}

/** How the days of cover compare with how long a delivery takes (HIS-052). */
export type StockCoverStatus = 'Unknown' | 'Covered' | 'Tight' | 'Short';

/**
 * Days of cover for one item at one warehouse: on-hand over the recent daily rate of issue, and the
 * supplier's measured lead time. `coverDays` is null when nothing was issued in the window — stock that
 * is not moving is not running out, and the page shows a dash rather than infinity.
 */
export interface StockCover {
  itemId: string;
  warehouseId: string;
  onHand: number;
  averageDailyConsumption: number;
  coverDays: number | null;
  supplierLeadTimeDays: number | null;
  status: StockCoverStatus;
}
