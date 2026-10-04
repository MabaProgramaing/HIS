/** Where a prescription sits over its life (spec §13; HIS-083). */
export type OutpatientPrescriptionStatus = 'Active' | 'Completed' | 'Expired' | 'Cancelled';

/**
 * Why a fill was refused. An enum rather than a message, so the page says the right thing in either
 * language and a report can count how often each one is overridden.
 */
export type RefillBlockReason = 'None' | 'NotYetValid' | 'Expired' | 'NoFillsRemaining' | 'TooSoon' | 'DuplicateDispense';

/** One collection against a prescription, tied to the dispense that supplied it. */
export interface OutpatientPrescriptionFill {
  id: string;
  dispenseId: string;
  dispenseNumber: string;
  fillNumber: number;
  quantity: number;
  daysSupply: number | null;
  filledAt: string;
  filledByUserId: string;
  filledByName: string;
  overriddenBlock: RefillBlockReason | null;
  overrideReasonItemId: string | null;
  overrideReasonName: string | null;
}

export interface OutpatientPrescription {
  id: string;
  pharmacyOrderId: string;
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  medicationConceptId: string | null;
  medicationDisplay: string;
  doseDisplay: string | null;
  frequencyDisplay: string | null;
  status: OutpatientPrescriptionStatus;
  validFrom: string;
  validUntil: string;
  quantityPerFill: number;
  daysSupply: number | null;
  refillsAllowed: number;
  fillsAllowed: number;
  fillsUsed: number;
  fillsRemaining: number;
  lastFilledAt: string | null;
  earliestNextFill: string | null;
  isExternal: boolean;
  externalPrescriberName: string | null;
  externalPrescriberLicence: string | null;
  externalDocumentReference: string | null;
  fills: OutpatientPrescriptionFill[];
}

/** What stands in the way of filling now, and whether a pharmacist may go past it. */
export interface RefillEligibility {
  outpatientPrescriptionId: string;
  block: RefillBlockReason;
  isBlocked: boolean;
  isOverridable: boolean;
  earliestNextFill: string | null;
  fillsRemaining: number;
  nextFillNumber: number;
  duplicateMedicationDisplay: string | null;
  duplicateDispensedAt: string | null;
}

export interface OutpatientDispensingPolicy {
  id: string | null;
  facilityId: string | null;
  refillTolerancePercent: number;
  duplicateWindowDays: number;
  defaultValidityDays: number;
  maxRefills: number;
  allowPharmacistOverride: boolean;
  allowExternalPrescriptionEntry: boolean;
  source: string;
}

export interface CreateOutpatientPrescriptionRequest {
  pharmacyOrderId: string;
  quantityPerFill: number;
  refillsAllowed: number;
  daysSupply?: number | null;
  validFrom?: string | null;
  validUntil?: string | null;
}

export interface EnterExternalPrescriptionRequest {
  patientId: string;
  encounterId: string;
  pharmacyLocationId: string;
  medicationName: string;
  dose: string;
  route: string;
  frequency: string;
  quantityPerFill: number;
  refillsAllowed: number;
  externalPrescriberName: string;
  externalPrescriberLicence?: string | null;
  externalDocumentReference?: string | null;
  medicationConceptId?: string | null;
  strength?: string | null;
  daysSupply?: number | null;
  validFrom?: string | null;
  validUntil?: string | null;
  instructions?: string | null;
}
