export type DisposalReason =
  | 'Expired'
  | 'Damaged'
  | 'Contaminated'
  | 'Recalled'
  | 'TemperatureExcursion'
  | 'FailedInspection'
  | 'OpenedUnused'
  | 'Other';

/** The regulated waste stream the goods leave through — not cosmetic, and not interchangeable. */
export type DisposalMethod =
  | 'GeneralWaste'
  | 'PharmaceuticalWaste'
  | 'CytotoxicWaste'
  | 'Sharps'
  | 'Incineration'
  | 'ReturnToManufacturer'
  | 'RegulatoryHandover';

export type DisposalRequestStatus =
  | 'Draft'
  | 'Submitted'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Disposed'
  | 'Rejected'
  | 'Cancelled';

export type DisposalSourceStockStatus = 'Available' | 'Quarantine' | 'Damaged' | 'Expired' | 'RecallHold';

export interface DisposalRequest {
  id: string;
  number: string;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  locationId: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  stockSerialId: string | null;
  quantity: number;
  sourceStockStatus: DisposalSourceStockStatus;
  reason: DisposalReason;
  method: DisposalMethod;
  status: DisposalRequestStatus;
  justification: string;
  estimatedValue: number | null;
  requestedByUserId: string | null;
  requestedAt: string;
  approvedByUserId: string | null;
  approvedAt: string | null;
  rejectionReason: string | null;
  disposedAt: string | null;
  disposedByUserId: string | null;
  witnessedByUserId: string | null;
  destructionCertificateReference: string | null;
  postedTransactionId: string | null;
  notes: string | null;
  createdAt: string;
}

export interface CreateDisposalRequest {
  itemId: string;
  quantity: number;
  warehouseId: string;
  reason: DisposalReason;
  method: DisposalMethod;
  justification: string;
  sourceStockStatus: DisposalSourceStockStatus;
  locationId: string | null;
  stockLotId: string | null;
  stockSerialId: string | null;
  estimatedValue: number | null;
  notes: string | null;
  submitImmediately: boolean;
}

export interface RecordDisposalRequest {
  witnessedByUserId: string | null;
  destructionCertificateReference: string | null;
}

export const DISPOSAL_REASONS: readonly DisposalReason[] = [
  'Expired',
  'Damaged',
  'Contaminated',
  'Recalled',
  'TemperatureExcursion',
  'FailedInspection',
  'OpenedUnused',
  'Other',
];

export const DISPOSAL_METHODS: readonly DisposalMethod[] = [
  'GeneralWaste',
  'PharmaceuticalWaste',
  'CytotoxicWaste',
  'Sharps',
  'Incineration',
  'ReturnToManufacturer',
  'RegulatoryHandover',
];

export const DISPOSAL_STATUSES: readonly DisposalRequestStatus[] = [
  'Draft',
  'Submitted',
  'PendingExternalApproval',
  'Approved',
  'Disposed',
  'Rejected',
  'Cancelled',
];

export const DISPOSAL_SOURCE_STATUSES: readonly DisposalSourceStockStatus[] = [
  'Quarantine',
  'Damaged',
  'Expired',
  'RecallHold',
  'Available',
];
