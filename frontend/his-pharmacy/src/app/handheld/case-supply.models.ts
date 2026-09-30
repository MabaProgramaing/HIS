/** Where a case supply record has got to (spec §14; HIS-126). */
export type CaseSupplyStatus = 'Open' | 'Reconciled' | 'Closed' | 'Cancelled';

export interface CaseSupplyLine {
  id: string;
  medicationProductId: string;
  productName: string;
  medicationConceptId: string;
  inventoryItemId: string;
  stockLotId: string | null;
  lotNumber: string | null;
  isControlled: boolean;
  issuedQuantity: number;
  usedQuantity: number;
  wastedQuantity: number;
  returnedQuantity: number;
  variance: number;
  hasVariance: boolean;
  isVarianceExplained: boolean;
  varianceReason: string | null;
  varianceReasonItemId: string | null;
  controlledRegisterEntryId: string | null;
}

/**
 * A medicine the anaesthetic chart records as given that was never issued to this case.
 *
 * A presence check, not a sum: the chart's dose is free text and is never parsed, so this says
 * *that* something arrived from somewhere unaccounted for, never *how much*.
 */
export interface UnissuedAdministration {
  anaesthesiaEventId: string;
  medicationDefinitionId: string | null;
  description: string;
  occurredAt: string;
  dose: string | null;
  route: string | null;
}

export interface CaseSupply {
  id: string;
  surgeryCaseId: string;
  pharmacyLocationId: string;
  locationName: string;
  status: CaseSupplyStatus;
  openedAt: string;
  openedByUserId: string;
  openedByName: string;
  reconciledAt: string | null;
  countedByUserId: string | null;
  countedByName: string | null;
  witnessUserId: string | null;
  witnessName: string | null;
  closedAt: string | null;
  hasControlledLine: boolean;
  unexplainedVarianceCount: number;
  notes: string | null;
  lines: CaseSupplyLine[];
  givenButNotIssued: UnissuedAdministration[];
}

export interface AccountForLineRequest {
  used: number;
  wasted: number;
  returned: number;
  varianceReason?: string | null;
  varianceReasonItemId?: string | null;
}
