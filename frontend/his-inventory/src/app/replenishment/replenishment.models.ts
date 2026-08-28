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
