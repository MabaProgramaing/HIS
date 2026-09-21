/** Which medication lines a facility wants a pharmacist to accept at goods receipt (spec §11; HIS-077). */
export type PharmaceuticalAcceptanceScope = 'None' | 'ControlledAndHighAlert' | 'ColdChain' | 'AllMedications';

export type PharmaceuticalAcceptanceOutcome = 'Pending' | 'Accepted' | 'Rejected';

/** One received medication lot waiting on (or decided by) a pharmacist. */
export interface PharmaceuticalAcceptance {
  id: string;
  goodsReceiptId: string;
  goodsReceiptNumber: string;
  goodsReceiptLineId: string;
  inventoryItemId: string;
  itemCode: string;
  itemName: string;
  warehouseId: string;
  warehouseName: string;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  medicationProductId: string;
  productCode: string;
  brandNameEn: string;
  medicationConceptId: string;
  medicationGenericName: string;
  isControlled: boolean;
  isHighAlert: boolean;
  receivedQuantity: number;
  expectedManufacturerId: string | null;
  expectedManufacturerName: string | null;
  receivedManufacturerId: string | null;
  receivedManufacturerName: string | null;
  manufacturerMatches: boolean;
  requiresColdChainEvidence: boolean;
  requiresCertificateOfAnalysis: boolean;
  outcome: PharmaceuticalAcceptanceOutcome;
  manufacturerApproved: boolean;
  coldChainEvidenceSeen: boolean;
  certificateOfAnalysisSeen: boolean;
  lotAndExpiryLegible: boolean;
  rejectionReasonItemId: string | null;
  rejectionReasonName: string | null;
  comments: string | null;
  decidedByUserId: string | null;
  decidedByName: string | null;
  decidedAt: string | null;
  quarantineTransactionId: string | null;
  raisedAt: string;
}

export interface AcceptanceDecisionRequest {
  accept: boolean;
  manufacturerApproved: boolean;
  coldChainEvidenceSeen: boolean;
  certificateOfAnalysisSeen: boolean;
  lotAndExpiryLegible: boolean;
  rejectionReasonItemId?: string | null;
  comments?: string | null;
}

export interface PharmaceuticalAcceptancePolicy {
  id: string | null;
  facilityId: string | null;
  scope: PharmaceuticalAcceptanceScope;
  requireColdChainEvidence: boolean;
  requireCertificateOfAnalysis: boolean;
  source: string;
}
