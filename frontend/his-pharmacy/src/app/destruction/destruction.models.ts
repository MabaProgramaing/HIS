/**
 * Waste and destruction beyond controlled drugs (spec §28; HIS-124, screens by HIS-167).
 *
 * Controlled stock has its own chain, its own controller and its own page — a controlled medication is
 * refused by these endpoints on purpose, so this is not the controlled register under another name.
 */

/** Where a batch is in its life. Nothing leaves the shelf before `Destroyed`. */
export type DestructionBatchStatus = 'Draft' | 'Authorised' | 'Destroyed' | 'Cancelled';

/**
 * The waste stream the goods must leave the hospital through.
 *
 * Not cosmetic: pharmaceutical, cytotoxic and sharps waste are each subject to different handling and
 * different destruction evidence, and getting it wrong is a regulatory failure rather than a stock error.
 */
export type DisposalMethod =
  | 'GeneralWaste'
  | 'PharmaceuticalWaste'
  | 'CytotoxicWaste'
  | 'Sharps'
  | 'Incineration'
  | 'ReturnToManufacturer'
  | 'RegulatoryHandover';

export const DISPOSAL_METHODS: DisposalMethod[] = [
  'Incineration',
  'PharmaceuticalWaste',
  'CytotoxicWaste',
  'Sharps',
  'GeneralWaste',
  'ReturnToManufacturer',
  'RegulatoryHandover',
];

/** Why the stock is being destroyed. This is what the waste report groups by. */
export type DisposalReason =
  | 'Expired'
  | 'Damaged'
  | 'Contaminated'
  | 'Recalled'
  | 'TemperatureExcursion'
  | 'FailedInspection'
  | 'OpenedUnused'
  | 'Other';

export const DISPOSAL_REASONS: DisposalReason[] = [
  'Expired',
  'Damaged',
  'Contaminated',
  'Recalled',
  'TemperatureExcursion',
  'FailedInspection',
  'OpenedUnused',
  'Other',
];

export interface DestructionBatchLine {
  id: string;
  medicationProductId: string;
  productName: string;
  inventoryItemId: string;
  warehouseId: string;
  stockLotId: string | null;
  lotNumber: string | null;
  expiryDate: string | null;
  quantity: number;
  reason: DisposalReason;
  reasonItemId: string | null;
  reasonName: string | null;
  /** Set once the batch is destroyed: the ledger row that took the stock out. */
  inventoryTransactionId: string | null;
  disposalRequestId: string | null;
}

export interface DestructionBatch {
  id: string;
  number: string;
  pharmacyLocationId: string;
  locationName: string;
  status: DestructionBatchStatus;
  method: DisposalMethod;
  createdOn: string;
  createdByUserId: string;
  createdByName: string;
  authorisedAt: string | null;
  authorisedByUserId: string | null;
  authorisedByName: string | null;
  witnessUserId: string | null;
  witnessName: string | null;
  destroyedAt: string | null;
  destroyedByUserId: string | null;
  destroyedByName: string | null;
  certificateAttachmentId: string | null;
  certificateReference: string | null;
  totalQuantity: number;
  lineCount: number;
  notes: string | null;
  lines: DestructionBatchLine[];
}

/** One row of the waste report: a reason, and what left under it. */
export interface WasteReportRow {
  reason: DisposalReason;
  batchCount: number;
  lineCount: number;
  quantity: number;
  productCount: number;
}

/**
 * What was destroyed over a period and why.
 *
 * Controlled and non-controlled are counted separately and both are shown, because they are destroyed
 * under different rules and reported to different people — a single total would be useless to both.
 */
export interface WasteReport {
  fromDate: string;
  toDate: string;
  totalQuantityDestroyed: number;
  batchesDestroyed: number;
  controlledDestructions: number;
  controlledQuantityDestroyed: number;
  byReason: WasteReportRow[];
}

/**
 * What a batch is waiting for, as one word the register can show.
 *
 * The spine is open → authorise → destroy → certificate, and the step a pharmacist must take next is
 * not derivable from the status alone: a destroyed batch still owes its certificate, which is the
 * document a regulator asks for and the one most easily forgotten once the stock is gone.
 */
export type DestructionNextStep = 'AddLines' | 'Authorise' | 'Destroy' | 'FileCertificate' | 'Complete' | 'None';

export function destructionNextStep(batch: DestructionBatch): DestructionNextStep {
  if (batch.status === 'Cancelled') {
    return 'None';
  }

  if (batch.status === 'Draft') {
    return batch.lineCount === 0 ? 'AddLines' : 'Authorise';
  }

  if (batch.status === 'Authorised') {
    return 'Destroy';
  }

  return batch.certificateAttachmentId ? 'Complete' : 'FileCertificate';
}
