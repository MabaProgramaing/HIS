export type DepartmentRequisitionStatus =
  | 'Draft'
  | 'Requested'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Picking'
  | 'Issued'
  | 'InTransit'
  | 'Received'
  | 'Closed'
  | 'Rejected'
  | 'Cancelled';

export type DepartmentRequisitionPriority = 'Routine' | 'Urgent' | 'Emergency';

export interface DepartmentRequisitionLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  requestedQuantity: number;
  issuedQuantity: number;
  unfulfilledQuantity: number;
  outstandingQuantity: number;
  unfulfilledReason: string | null;
  note: string | null;
  /** What the supplying store can actually cover right now. */
  availableAtSupplier: number;
}

export interface DepartmentRequisition {
  id: string;
  number: string;
  requestingWarehouseId: string;
  requestingWarehouseName: string;
  requestingWarehouseArabicName: string | null;
  supplyingWarehouseId: string;
  supplyingWarehouseName: string;
  supplyingWarehouseArabicName: string | null;
  neededByDate: string | null;
  priority: DepartmentRequisitionPriority;
  status: DepartmentRequisitionStatus;
  patientReferenceId: string | null;
  procedureReferenceId: string | null;
  costCenterReference: string | null;
  destinationLocationId: string | null;
  destinationLocationName: string | null;
  requestedByUserId: string | null;
  requestedByUserName: string | null;
  issuedByUserId: string | null;
  issuedByUserName: string | null;
  issuedAt: string | null;
  receivedByUserId: string | null;
  receivedByUserName: string | null;
  receivedAt: string | null;
  notes: string | null;
  closureExplanation: string | null;
  totalRequestedQuantity: number;
  totalIssuedQuantity: number;
  totalOutstandingQuantity: number;
  hasBackorder: boolean;
  createdAt: string;
  lines: DepartmentRequisitionLine[];
}

export interface DepartmentRequisitionSummary {
  id: string;
  number: string;
  requestingWarehouseName: string;
  requestingWarehouseArabicName: string | null;
  supplyingWarehouseName: string;
  supplyingWarehouseArabicName: string | null;
  neededByDate: string | null;
  priority: DepartmentRequisitionPriority;
  status: DepartmentRequisitionStatus;
  totalRequestedQuantity: number;
  totalOutstandingQuantity: number;
  hasBackorder: boolean;
  createdAt: string;
}

export interface CreateDepartmentRequisitionLineInput {
  itemId: string;
  requestedQuantity: number;
  note: string | null;
}

export interface CreateDepartmentRequisitionRequest {
  requestingWarehouseId: string;
  supplyingWarehouseId: string;
  lines: CreateDepartmentRequisitionLineInput[];
  priority: DepartmentRequisitionPriority;
  neededByDate: string | null;
  patientReferenceId: string | null;
  procedureReferenceId: string | null;
  costCenterReference: string | null;
  destinationLocationId: string | null;
  notes: string | null;
  submitImmediately: boolean;
}

// ---- Picking -----------------------------------------------------------------------------------

export type PickListStatus = 'Open' | 'InProgress' | 'Completed' | 'Cancelled';

export type PickLineStatus = 'Pending' | 'Picked' | 'PartiallyPicked' | 'Unavailable';

export interface PickLine {
  id: string;
  departmentRequisitionLineId: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  requestedQuantity: number;
  pickedQuantity: number;
  suggestedStockLotId: string | null;
  suggestedLotNumber: string | null;
  suggestedExpiryDate: string | null;
  pickedStockLotId: string | null;
  pickedLotNumber: string | null;
  pickedExpiryDate: string | null;
  isLotOverride: boolean;
  overrideReason: string | null;
  unavailableReason: string | null;
  status: PickLineStatus;
}

export interface PickList {
  id: string;
  number: string;
  departmentRequisitionId: string;
  departmentRequisitionNumber: string;
  supplyingWarehouseId: string;
  supplyingWarehouseName: string;
  supplyingWarehouseArabicName: string | null;
  status: PickListStatus;
  assignedPickerUserId: string | null;
  assignedPickerUserName: string | null;
  completedAt: string | null;
  notes: string | null;
  createdAt: string;
  lines: PickLine[];
}

export interface PickListSummary {
  id: string;
  number: string;
  departmentRequisitionId: string;
  departmentRequisitionNumber: string;
  supplyingWarehouseName: string;
  supplyingWarehouseArabicName: string | null;
  status: PickListStatus;
  lineCount: number;
  pendingLineCount: number;
  createdAt: string;
}

export interface ConfirmPickRequest {
  pickedQuantity: number;
  pickedStockLotId: string | null;
  pickedLotNumber: string | null;
  pickedExpiryDate: string | null;
  pickedLocationId: string | null;
  overrideReason: string | null;
}

// ---- Multi-step transfers -------------------------------------------------------------------------

export type StockTransferStatus =
  | 'Draft'
  | 'Requested'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Picked'
  | 'Dispatched'
  | 'InTransit'
  | 'Received'
  | 'Closed'
  | 'Rejected'
  | 'Cancelled';

export type TransferDiscrepancyResolution =
  | 'Pending'
  | 'AcceptedShortage'
  | 'FoundInTransit'
  | 'WrittenOff'
  | 'ReturnedToSource'
  | 'UnderInvestigation';

export interface StockTransferLine {
  id: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  quantity: number;
  dispatchedQuantity: number;
  receivedQuantity: number;
  varianceQuantity: number;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  hasDiscrepancy: boolean;
  discrepancyResolution: TransferDiscrepancyResolution;
  discrepancyNote: string | null;
}

export interface StockTransfer {
  id: string;
  number: string;
  sourceWarehouseId: string;
  sourceWarehouseName: string;
  sourceWarehouseArabicName: string | null;
  destinationWarehouseId: string;
  destinationWarehouseName: string;
  destinationWarehouseArabicName: string | null;
  status: StockTransferStatus;
  departmentRequisitionId: string | null;
  departmentRequisitionNumber: string | null;
  referenceNumber: string | null;
  dispatchedByUserId: string | null;
  dispatchedByUserName: string | null;
  dispatchedAt: string | null;
  receivedByUserId: string | null;
  receivedByUserName: string | null;
  receivedAt: string | null;
  notes: string | null;
  totalDispatchedQuantity: number;
  totalReceivedQuantity: number;
  totalVarianceQuantity: number;
  hasDiscrepancy: boolean;
  createdAt: string;
  lines: StockTransferLine[];
}

export interface StockTransferSummary {
  id: string;
  number: string;
  sourceWarehouseName: string;
  sourceWarehouseArabicName: string | null;
  destinationWarehouseName: string;
  destinationWarehouseArabicName: string | null;
  status: StockTransferStatus;
  totalDispatchedQuantity: number;
  totalVarianceQuantity: number;
  hasDiscrepancy: boolean;
  createdAt: string;
}

export interface CreateStockTransferLineInput {
  itemId: string;
  quantity: number;
  stockLotId: string | null;
  sourceLocationId: string | null;
  destinationLocationId: string | null;
}

export interface CreateStockTransferRequest {
  sourceWarehouseId: string;
  destinationWarehouseId: string;
  lines: CreateStockTransferLineInput[];
  departmentRequisitionId: string | null;
  referenceNumber: string | null;
  notes: string | null;
  submitImmediately: boolean;
}

export interface TransferLineQuantityInput {
  lineId: string;
  quantity: number;
}

// ---- Selectable value lists -------------------------------------------------------------------------

export const REQUISITION_PRIORITIES: readonly DepartmentRequisitionPriority[] = ['Routine', 'Urgent', 'Emergency'];

export const REQUISITION_STATUSES: readonly DepartmentRequisitionStatus[] = [
  'Draft',
  'Requested',
  'PendingExternalApproval',
  'Approved',
  'Picking',
  'InTransit',
  'Received',
  'Closed',
  'Rejected',
  'Cancelled',
];

export const TRANSFER_STATUSES: readonly StockTransferStatus[] = [
  'Draft',
  'Requested',
  'PendingExternalApproval',
  'Approved',
  'InTransit',
  'Received',
  'Closed',
  'Rejected',
  'Cancelled',
];

/** Pending is the unresolved state, so it is not offered as a resolution. */
export const TRANSFER_DISCREPANCY_RESOLUTIONS: readonly TransferDiscrepancyResolution[] = [
  'AcceptedShortage',
  'FoundInTransit',
  'WrittenOff',
  'ReturnedToSource',
  'UnderInvestigation',
];
