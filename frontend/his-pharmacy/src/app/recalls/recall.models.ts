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
  patientId: string | null;
  patientName: string | null;
  patientMrn: string | null;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  medicationName: string;
  quantity: number;
  dispensedAt: string | null;
  status: RecallFollowUpStatus;
  patientContactReference: string | null;
  evidenceReference: string | null;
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
  isReconciled: boolean;
}
