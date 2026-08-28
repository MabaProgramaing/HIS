export type ReturnType =
  | 'DepartmentToWarehouse'
  | 'PatientUnused'
  | 'WarehouseToSupplier'
  | 'PharmacyReturn'
  | 'TransferCorrection'
  | 'Other';

export type ReturnedCondition =
  | 'SealedUnopened'
  | 'OpenedUnused'
  | 'Damaged'
  | 'Expired'
  | 'TemperatureCompromised'
  | 'Contaminated'
  | 'Unknown';

/** Coming back is not the same as being usable again — that is what disposition decides. */
export type ReturnDisposition = 'ReturnToAvailable' | 'Quarantine' | 'Dispose' | 'RemainBlocked';

export type ReturnTransactionStatus = 'Draft' | 'Posted' | 'Cancelled';

export interface ReturnTransaction {
  id: string;
  number: string;
  returnType: ReturnType;
  itemId: string;
  itemCode: string;
  itemName: string;
  itemArabicName: string | null;
  stockLotId: string | null;
  lotNumber: string | null;
  stockSerialId: string | null;
  quantity: number;
  warehouseId: string;
  warehouseName: string;
  warehouseArabicName: string | null;
  condition: ReturnedCondition;
  disposition: ReturnDisposition;
  status: ReturnTransactionStatus;
  reason: string;
  sourceDocumentReference: string | null;
  sourceTransactionId: string | null;
  postedTransactionId: string | null;
  returnedAt: string;
  postedAt: string | null;
  evidenceNote: string | null;
  createdAt: string;
}

export interface CreateReturnRequest {
  returnType: ReturnType;
  itemId: string;
  quantity: number;
  warehouseId: string;
  reason: string;
  condition: ReturnedCondition;
  disposition: ReturnDisposition | null;
  stockLotId: string | null;
  stockSerialId: string | null;
  sourceTransactionId: string | null;
  sourceDocumentId: string | null;
  sourceDocumentReference: string | null;
  sourceLocationId: string | null;
  destinationLocationId: string | null;
  evidenceNote: string | null;
  postImmediately: boolean;
}

export const RETURN_TYPES: readonly ReturnType[] = [
  'DepartmentToWarehouse',
  'PatientUnused',
  'WarehouseToSupplier',
  'PharmacyReturn',
  'TransferCorrection',
  'Other',
];

export const RETURNED_CONDITIONS: readonly ReturnedCondition[] = [
  'SealedUnopened',
  'OpenedUnused',
  'Damaged',
  'Expired',
  'TemperatureCompromised',
  'Contaminated',
  'Unknown',
];

export const RETURN_DISPOSITIONS: readonly ReturnDisposition[] = [
  'ReturnToAvailable',
  'Quarantine',
  'Dispose',
  'RemainBlocked',
];

export const RETURN_STATUSES: readonly ReturnTransactionStatus[] = ['Draft', 'Posted', 'Cancelled'];

/**
 * Mirrors the server's conservative default so the form shows the same answer the API would choose.
 * Only sealed stock is presumed usable.
 */
export function defaultDispositionFor(condition: ReturnedCondition): ReturnDisposition {
  if (condition === 'SealedUnopened') {
    return 'ReturnToAvailable';
  }

  if (condition === 'Expired' || condition === 'Contaminated') {
    return 'Dispose';
  }

  return 'Quarantine';
}
