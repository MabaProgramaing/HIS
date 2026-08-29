export type ControlledRegisterEntryType =
  | 'OpeningBalance'
  | 'Receipt'
  | 'IssueToPatient'
  | 'IssueToWard'
  | 'ReturnReceived'
  | 'Waste'
  | 'Destruction'
  | 'TransferOut'
  | 'TransferIn'
  | 'ReversalAdjustment'
  | 'CountAdjustment';

export type ControlledReconciliationStatus = 'Draft' | 'Balanced' | 'Discrepant' | 'Closed';

export type ControlledDiscrepancyStatus = 'Open' | 'UnderInvestigation' | 'Escalated' | 'Resolved';

export interface RegisterEntry {
  id: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productBrandName: string;
  stockLotId: string | null;
  lotNumber: string | null;
  entryType: ControlledRegisterEntryType;
  quantity: number;
  signedQuantity: number;
  /** The balance after this entry -- the column a paper register would carry. */
  runningBalance: number;
  occurredAt: string;
  performedByUserId: string;
  performedByName: string;
  witnessUserId: string | null;
  witnessName: string | null;
  patientId: string | null;
  patientName: string | null;
  inventoryTransactionId: string | null;
  reasonName: string | null;
  notes: string | null;
}

export interface ControlledRegister {
  pharmacyLocationId: string;
  medicationProductId: string;
  stockLotId: string | null;
  periodStart: string;
  periodEnd: string;
  openingBalance: number;
  closingBalance: number;
  entries: RegisterEntry[];
}

export interface ControlledReconciliation {
  id: string;
  number: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productBrandName: string;
  stockLotId: string | null;
  periodStart: string;
  periodEnd: string;
  openingBalance: number;
  expectedClosingBalance: number;
  countedClosingBalance: number;
  /** Counted minus expected. Negative is a shortfall; a surplus is not good news either. */
  variance: number;
  status: ControlledReconciliationStatus;
  countedByUserId: string;
  countedByName: string;
  witnessUserId: string;
  witnessName: string;
  closedAt: string | null;
  notes: string | null;
  discrepancyId: string | null;
  discrepancyNumber: string | null;
}

export interface ControlledDiscrepancy {
  id: string;
  number: string;
  controlledDrugReconciliationId: string;
  reconciliationNumber: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  medicationConceptId: string;
  medicationName: string;
  variance: number;
  isShortfall: boolean;
  status: ControlledDiscrepancyStatus;
  raisedByUserId: string;
  raisedByName: string;
  raisedAt: string;
  ownerUserId: string | null;
  ownerName: string | null;
  resolutionReasonItemId: string | null;
  resolutionReasonName: string | null;
  findings: string | null;
  evidenceReference: string | null;
  resolvedAt: string | null;
  escalatedAt: string | null;
}

export interface RecordReconciliationRequest {
  pharmacyLocationId: string;
  medicationProductId: string;
  periodStart: string;
  periodEnd: string;
  countedClosingBalance: number;
  witnessUserId: string;
  stockLotId: string | null;
  notes: string | null;
}
