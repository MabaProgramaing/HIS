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

// ---- Custody completion (spec §22, §47; HIS-090) ------------------------------------------------

/** Where a quantity is in the destruction chain. */
export type ControlledDestructionStatus = 'Collected' | 'HeldInDestructionStore' | 'Destroyed' | 'Cancelled';

/** What somebody did with controlled records — a read that leaves the building is an event too. */
export type ControlledAccessKind = 'RegisterExport' | 'PatientHistoryView';

/**
 * One row of the custody matrix. A null location means every location and a null schedule means
 * every schedule; both null is the enterprise-wide grant a small hospital uses.
 */
export interface ControlledAuthorization {
  id: string;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  roleId: string;
  roleName: string;
  controlledCategoryItemId: string | null;
  controlledCategoryName: string | null;
  effectiveFrom: string;
  effectiveTo: string | null;
  isActive: boolean;
  notes: string | null;
}

export interface GrantControlledAuthorizationRequest {
  roleId: string;
  effectiveFrom: string;
  pharmacyLocationId?: string | null;
  controlledCategoryItemId?: string | null;
  effectiveTo?: string | null;
  notes?: string | null;
}

export interface ControlledDestruction {
  id: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string | null;
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  stockLotId: string | null;
  quantity: number;
  status: ControlledDestructionStatus;
  collectedAt: string;
  collectedByUserId: string;
  collectedByName: string;
  collectionWitnessUserId: string;
  collectionWitnessName: string;
  heldAt: string | null;
  destructionStoreReference: string | null;
  destroyedAt: string | null;
  destroyedByUserId: string | null;
  destroyedByName: string | null;
  destructionWitnessUserId: string | null;
  destructionWitnessName: string | null;
  methodItemId: string | null;
  methodName: string | null;
  certificateReference: string | null;
  isWitnessedEndToEnd: boolean;
  notes: string | null;
}

export interface CollectForDestructionRequest {
  pharmacyLocationId: string;
  medicationProductId: string;
  quantity: number;
  witnessUserId: string;
  reasonItemId: string;
  stockLotId?: string | null;
  notes?: string | null;
}

export interface ControlledAccessRecord {
  id: string;
  kind: ControlledAccessKind;
  userId: string;
  userName: string;
  accessedAt: string;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  patientId: string | null;
  patientName: string | null;
  fromDate: string | null;
  toDate: string | null;
  rowCount: number;
  format: string | null;
}

/** One product's movements over the period, and the arithmetic that has to close (spec §22; HIS-116). */
export interface ControlledStatementLine {
  medicationConceptId: string;
  medicationName: string;
  medicationProductId: string;
  productName: string;
  controlledCategoryItemId: string | null;
  controlledCategoryName: string | null;
  openingBalance: number;
  received: number;
  returnedIn: number;
  transferredIn: number;
  issuedToPatients: number;
  issuedToWards: number;
  wasted: number;
  destroyed: number;
  transferredOut: number;
  adjustments: number;
  closingBalance: number;
  entryCount: number;
  totalInbound: number;
  totalOutbound: number;
}

/** A register closing Inventory does not agree with. Listed, never netted. */
export interface ControlledStatementMismatch {
  medicationProductId: string;
  productName: string;
  inventoryItemId: string;
  registerClosingBalance: number;
  inventoryOnHand: number;
  difference: number;
  explanation: string;
}

export interface ControlledPeriodStatement {
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  controlledCategoryItemId: string | null;
  controlledCategoryName: string | null;
  periodStart: string;
  periodEnd: string;
  generatedAt: string;
  lines: ControlledStatementLine[];
  mismatches: ControlledStatementMismatch[];
  isReconciled: boolean;
}

/** What left the building, and the digest that identifies it. */
export interface ControlledStatementExport {
  statement: ControlledPeriodStatement;
  format: string;
  contentHash: string;
  content: string;
}

export interface ControlledRegisterExport {
  pharmacyLocationId: string;
  periodStart: string;
  periodEnd: string;
  format: string;
  rowCount: number;
  rows: ControlledRegisterExportRow[];
}

export interface ControlledRegisterExportRow {
  occurredAt: string;
  medicationName: string;
  productName: string | null;
  lotNumber: string | null;
  entryType: ControlledRegisterEntryType;
  quantity: number;
  performedByName: string;
  witnessName: string | null;
  patientName: string | null;
  reasonName: string | null;
  notes: string | null;
}

/** Green once the chain is complete end to end, amber while it is still in the building. */
export function destructionTone(status: ControlledDestructionStatus): 'success' | 'warn' | 'danger' | 'secondary' {
  switch (status) {
    case 'Destroyed':
      return 'success';
    case 'Cancelled':
      return 'secondary';
    case 'HeldInDestructionStore':
      return 'warn';
    default:
      return 'danger';
  }
}

/**
 * What still has to happen to this quantity. A chain with nothing outstanding says so rather than
 * repeating its status back at the reader.
 */
export function destructionNextStep(destruction: ControlledDestruction): string | null {
  switch (destruction.status) {
    case 'Collected':
      return 'moveToStore';
    case 'HeldInDestructionStore':
      return 'destroy';
    default:
      return null;
  }
}
