/** Where the medication history came from (spec §29; HIS-095). */
export type MedicationHistorySource =
  | 'PatientOrFamily'
  | 'PreviousHospitalRecord'
  | 'CommunityPharmacyRecord'
  | 'PatientsOwnMedicines'
  | 'ReferralLetter'
  | 'NotObtained';

export type MedicationHistoryConfidence = 'High' | 'Moderate' | 'Low';

/** What the pharmacist decided about one medicine at a care transition. */
export type ReconciliationAction =
  | 'Continue'
  | 'Stop'
  | 'Hold'
  | 'Change'
  | 'Substitute'
  | 'New'
  | 'NeedsClarification';

export type MedicationTransitionType = 'Admission' | 'Transfer' | 'Discharge' | 'OutpatientReview';

export type PharmacyReconciliationStatus = 'InProgress' | 'Completed';

export type ClarificationStatus = 'Open' | 'Answered' | 'Withdrawn';

export interface ReconciliationItem {
  id: string;
  medicationOrderId: string | null;
  pharmacyOrderId: string | null;
  medicationReconciliationId: string | null;
  medicationDisplay: string;
  action: ReconciliationAction;
  reasonItemId: string | null;
  reasonName: string | null;
  notes: string | null;
  prescriberClarificationId: string | null;
  clarificationQuestion: string | null;
  clarificationStatus: ClarificationStatus | null;
  interventionId: string | null;
  decidedAt: string | null;
  isOpenDiscrepancy: boolean;
}

export interface ReconciliationReview {
  id: string;
  patientId: string;
  patientName: string;
  mrn: string | null;
  encounterId: string;
  transitionType: MedicationTransitionType;
  status: PharmacyReconciliationStatus;
  historySource: MedicationHistorySource | null;
  historyConfidence: MedicationHistoryConfidence | null;
  historyObtainedAt: string | null;
  completedAt: string | null;
  notes: string | null;
  openDiscrepancyCount: number;
  items: ReconciliationItem[];
}

export const RECONCILIATION_ACTIONS: ReconciliationAction[] = [
  'Continue',
  'Stop',
  'Hold',
  'Change',
  'Substitute',
  'New',
  'NeedsClarification',
];

export const HISTORY_SOURCES: MedicationHistorySource[] = [
  'PatientOrFamily',
  'PreviousHospitalRecord',
  'CommunityPharmacyRecord',
  'PatientsOwnMedicines',
  'ReferralLetter',
  'NotObtained',
];

export const HISTORY_CONFIDENCES: MedicationHistoryConfidence[] = ['High', 'Moderate', 'Low'];

/**
 * Whether a decision has to name its reason. Continuing a medicine needs no explanation; stopping,
 * changing or substituting one does, because that is the answer somebody wants at the next
 * transition. Mirrors `ReconciliationRules.NeedsAReason` so the form asks before the server refuses.
 */
export function needsAReason(action: ReconciliationAction): boolean {
  return action === 'Stop' || action === 'Change' || action === 'Substitute' || action === 'Hold';
}

/** Whether the decision is one only the prescriber can take, so the form asks for the question. */
export function needsThePrescriber(action: ReconciliationAction): boolean {
  return action === 'NeedsClarification';
}

/** A medicine still waiting on the prescriber is the row worth reading first. */
export function actionTone(action: ReconciliationAction): 'danger' | 'warn' | 'success' | 'secondary' {
  if (action === 'NeedsClarification') {
    return 'danger';
  }

  if (action === 'Stop' || action === 'Hold') {
    return 'warn';
  }

  return action === 'Continue' ? 'success' : 'secondary';
}

/** A history nobody could obtain is never high confidence — the server enforces it; the form shows it. */
export function confidenceFor(
  source: MedicationHistorySource,
  chosen: MedicationHistoryConfidence,
): MedicationHistoryConfidence {
  return source === 'NotObtained' ? 'Low' : chosen;
}
