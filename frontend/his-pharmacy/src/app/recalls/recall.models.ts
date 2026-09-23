export type RecallFollowUpStatus =
  | 'Pending'
  | 'Acknowledged'
  | 'PatientContacted'
  | 'Returned'
  | 'Destroyed'
  | 'NotRetrievable';

export const RECALL_FOLLOW_UP_OUTCOMES: RecallFollowUpStatus[] = [
  'Acknowledged',
  'PatientContacted',
  'Returned',
  'Destroyed',
  'NotRetrievable',
];

export type ProductRecallStatus = 'Draft' | 'Active' | 'Closed' | 'Cancelled';

/** How the recalled lot left the pharmacy (spec §39; HIS-096). */
export type RecallExposureKind = 'Dispense' | 'Preparation' | 'Kit' | 'FloorStock';

export type RecallClassification = 'ClassI' | 'ClassII' | 'ClassIII';

export interface PharmacyRecall {
  id: string;
  number: string;
  itemName: string;
  reason: string;
  status: ProductRecallStatus;
  classification: RecallClassification;
  announcedAt: string;
  lotCount: number;
  followUpCount: number;
  openFollowUpCount: number;
}

export interface RecallFollowUp {
  id: string;
  productRecallId: string;
  stockLotId: string;
  lotNumber: string | null;
  dispenseLineId: string | null;
  dispenseNumber: string | null;
  compoundedPreparationId: string | null;
  batchNumber: string | null;
  medicationKitId: string | null;
  kitCode: string | null;
  floorStockReplenishmentLineId: string | null;
  exposureKind: RecallExposureKind;
  wardId: string | null;
  wardName: string | null;
  patientId: string | null;
  patientName: string | null;
  patientMrn: string | null;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  medicationName: string;
  quantity: number;
  retrievedQuantity: number;
  unaccountedQuantity: number;
  dispensedAt: string | null;
  status: RecallFollowUpStatus;
  acknowledgedAt: string | null;
  patientContactReference: string | null;
  evidenceReference: string | null;
  attachmentId: string | null;
  notes: string | null;
  resolvedByUserId: string | null;
  resolvedByName: string | null;
  resolvedAt: string | null;
  isClosed: boolean;
}

export interface RecallReconciliation {
  productRecallId: string;
  totalFollowUps: number;
  openFollowUps: number;
  quantityDistributed: number;
  quantityReturned: number;
  quantityDestroyed: number;
  quantityNotRetrievable: number;
  quantityBlocked: number;
  quantityQuarantined: number;
  quarantineShortfall: number;
  quantityUnaccounted: number;
  canClose: boolean;
  isReconciled: boolean;
}

/** One row of the traceability report: where it went and how much is still there. */
export interface RecallExposureGroup {
  exposureKind: RecallExposureKind;
  wardId: string | null;
  wardName: string | null;
  followUps: number;
  patients: number;
  distributed: number;
  retrieved: number;
  unaccounted: number;
}

export interface RecallTraceability {
  productRecallId: string;
  number: string;
  reason: string;
  status: ProductRecallStatus;
  announcedAt: string;
  closedAt: string | null;
  reconciliation: RecallReconciliation;
  exposure: RecallExposureGroup[];
  followUps: RecallFollowUp[];
}

/**
 * What still has to happen before the recall can be closed, in the words a pharmacist would use.
 * Mirrors `RecallClosureRules` so the screen explains the refusal instead of waiting for it.
 */
export function closureBlockers(reconciliation: RecallReconciliation): string[] {
  const blockers: string[] = [];

  if (reconciliation.openFollowUps > 0) {
    blockers.push('openFollowUps');
  }

  if (reconciliation.quantityUnaccounted > 0) {
    blockers.push('unaccounted');
  }

  return blockers;
}

/** A shelf shortfall does not block closure, but the closure note has to explain it. */
export function needsShortfallExplanation(reconciliation: RecallReconciliation): boolean {
  return reconciliation.quarantineShortfall > 0;
}

/** Unaccounted units are what a regulator asks about first, so they colour the row. */
export function exposureTone(group: RecallExposureGroup): 'danger' | 'success' | 'secondary' {
  if (group.unaccounted > 0) {
    return 'danger';
  }

  return group.distributed > 0 ? 'success' : 'secondary';
}
