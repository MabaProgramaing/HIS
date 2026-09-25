/** SalesOrder reservations are made and released by Billing sales orders, never created here. */
export type ReservationType = 'Patient' | 'Procedure' | 'DepartmentRequest' | 'PlannedKit' | 'EmergencyAllocation' | 'SalesOrder';

/** Hard holds withhold the stock; soft records intent without blocking anyone else. */
export type ReservationStrength = 'Soft' | 'Hard';

export type ReservationStatus = 'Active' | 'Consumed' | 'Released' | 'Expired';

export interface StockReservation {
  id: string;
  number: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  quantity: number;
  consumedQuantity: number;
  remainingQuantity: number;
  type: ReservationType;
  strength: ReservationStrength;
  status: ReservationStatus;
  sourceReferenceId: string | null;
  sourceReferenceType: string | null;
  ownerUserId: string | null;
  ownerUserName: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  expiresAt: string | null;
  createdAt: string;
  closedAt: string | null;
  notes: string | null;
}

export interface ReservationCoverage {
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  availableQuantity: number;
  hardReservedQuantity: number;
  softReservedQuantity: number;
  availableToPromise: number;
  activeReservationCount: number;
}

export interface CreateStockReservationRequest {
  itemId: string;
  warehouseId: string;
  quantity: number;
  type: ReservationType;
  strength: ReservationStrength;
  sourceReferenceId: string | null;
  sourceReferenceType: string | null;
  stockLotId: string | null;
  locationId: string | null;
  expiresAt: string | null;
  notes: string | null;
}

export interface IssueReservationRequest {
  quantity: number;
  destinationWarehouseId: string | null;
  referenceNumber: string | null;
}

export const RESERVATION_TYPES: readonly ReservationType[] = [
  'Patient',
  'Procedure',
  'DepartmentRequest',
  'PlannedKit',
  'EmergencyAllocation',
];

export const RESERVATION_STRENGTHS: readonly ReservationStrength[] = ['Hard', 'Soft'];

export const RESERVATION_STATUSES: readonly ReservationStatus[] = ['Active', 'Consumed', 'Released', 'Expired'];
