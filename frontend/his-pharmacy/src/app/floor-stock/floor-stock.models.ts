/** How a ward's floor stock is topped up (spec §38; HIS-078). */
export type FloorStockReplenishmentMethod = 'ParLevel' | 'ConsumptionBased';

export type FloorStockReplenishmentStatus = 'Dispatched' | 'Received' | 'Cancelled';

export interface FloorStockListLine {
  id: string;
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  medicationConceptId: string;
  medicationGenericName: string;
  inventoryItemId: string;
  itemCode: string;
  parQuantity: number;
  maxQuantity: number;
  requiresWitness: boolean;
  isControlled: boolean;
  isHighAlert: boolean;
  isActive: boolean;
}

/** What a ward is approved to hold on the floor. */
export interface FloorStockList {
  id: string;
  wardId: string;
  wardCode: string;
  wardNameEn: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  destinationWarehouseId: string;
  destinationWarehouseName: string;
  destinationLocationId: string | null;
  responsibleNurseManagerUserId: string | null;
  responsibleNurseManagerName: string | null;
  method: FloorStockReplenishmentMethod;
  consumptionWindowDays: number;
  requiresWitnessOnReceipt: boolean;
  isActive: boolean;
  notes: string | null;
  lines: FloorStockListLine[];
}

/** What the ward holds now, from Inventory's balances, against what it should. */
export interface FloorStockStatusLine {
  floorStockListLineId: string;
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  medicationGenericName: string;
  inventoryItemId: string;
  itemCode: string;
  onHandQuantity: number;
  parQuantity: number;
  maxQuantity: number;
  varianceToPar: number;
  consumedInWindow: number;
  suggestedQuantity: number;
  isBelowPar: boolean;
  requiresWitness: boolean;
  isControlled: boolean;
  isHighAlert: boolean;
  earliestExpiry: string | null;
}

export interface FloorStockStatus {
  floorStockListId: string;
  wardId: string;
  wardNameEn: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  method: FloorStockReplenishmentMethod;
  consumptionWindowDays: number;
  requiresWitnessOnReceipt: boolean;
  asOf: string;
  lines: FloorStockStatusLine[];
}

export interface FloorStockReplenishmentLine {
  id: string;
  medicationProductId: string;
  productCode: string;
  medicationGenericName: string;
  onHandQuantity: number;
  parQuantity: number;
  maxQuantity: number;
  consumedQuantity: number;
  requestedQuantity: number;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  requiresWitness: boolean;
}

/** One top-up, and the Inventory transfer that carries it. */
export interface FloorStockReplenishment {
  id: string;
  floorStockListId: string;
  wardId: string;
  wardNameEn: string;
  stockTransferId: string;
  stockTransferNumber: string;
  method: FloorStockReplenishmentMethod;
  status: FloorStockReplenishmentStatus;
  requiresWitness: boolean;
  requestedByUserId: string;
  requestedByName: string | null;
  requestedAt: string;
  receivedByUserId: string | null;
  receivedByName: string | null;
  witnessUserId: string | null;
  witnessName: string | null;
  receivedAt: string | null;
  notes: string | null;
  lines: FloorStockReplenishmentLine[];
}

export interface SaveFloorStockListRequest {
  id?: string | null;
  wardId: string;
  pharmacyLocationId: string;
  destinationWarehouseId: string;
  destinationLocationId?: string | null;
  responsibleNurseManagerUserId?: string | null;
  method: FloorStockReplenishmentMethod;
  consumptionWindowDays: number;
  lines: { medicationProductId: string; parQuantity: number; maxQuantity: number }[];
  notes?: string | null;
}
