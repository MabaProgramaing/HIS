export type MedicationTransitionType = 'Admission' | 'Transfer' | 'Discharge' | 'OutpatientReview';

export type MedicationReconciliationClassification = 'Continue' | 'Stop' | 'Modify' | 'Hold' | 'Replace' | 'Unknown';

export interface MedicationReconciliation {
  id: string;
  patientId: string;
  encounterId: string;
  medicationOrderId: string;
  transitionType: MedicationTransitionType;
  classification: MedicationReconciliationClassification;
  notes: string | null;
  performedBy: string;
  performedAt: string;
}

export interface PerformMedicationReconciliationRequest {
  patientId: string;
  encounterId: string;
  medicationOrderId: string;
  transitionType: MedicationTransitionType;
  classification: MedicationReconciliationClassification;
  notes: string | null;
}

export const MEDICATION_TRANSITION_TYPE_OPTIONS: MedicationTransitionType[] = ['Admission', 'Transfer', 'Discharge', 'OutpatientReview'];

export const MEDICATION_RECONCILIATION_CLASSIFICATION_OPTIONS: MedicationReconciliationClassification[] = [
  'Continue',
  'Stop',
  'Modify',
  'Hold',
  'Replace',
  'Unknown',
];
