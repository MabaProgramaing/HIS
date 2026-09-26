import { OrderPriority, PatientParameters, PharmacyOrderStatus } from '../queue/queue.models';

// ---- Patient medication profile (HIS-065) --------------------------------------------------

export type ProfileEventKind = 'order' | 'verification' | 'clarification' | 'dispense' | 'delivery' | 'reversal' | 'return' | 'intervention';

export const PROFILE_EVENT_KINDS: readonly ProfileEventKind[] = [
  'order',
  'verification',
  'clarification',
  'dispense',
  'delivery',
  'reversal',
  'return',
  'intervention',
];

export interface ProfileEvent {
  kind: ProfileEventKind | string;
  id: string;
  occurredAt: string;
  title: string;
  detail: string | null;
  status: string | null;
  pharmacyOrderId: string | null;
  route: string;
}

export interface ProfileAlert {
  id: string;
  alertType: string;
  severity: string;
  message: string;
  recommendation: string | null;
  raisedAt: string;
}

export interface ProfileFlags {
  activeAllergies: string[];
  activeAlerts: ProfileAlert[];
  highAlertMedications: string[];
  controlledMedications: string[];
  restrictedAntimicrobials: string[];
  decisionSupportUnavailable: boolean;
}

export interface ProfilePendingOrder {
  id: string;
  medicationDisplay: string;
  status: PharmacyOrderStatus;
  priority: OrderPriority;
  receivedAt: string;
  isVerifiedForCurrentVersion: boolean;
  openClarificationCount: number;
}

export interface ProfileTimelinePage {
  items: ProfileEvent[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
}

// ---- Profile completeness and the admission delta (HIS-127) --------------------------------

/** Where a figure came from and how old it is. Every figure below carries one. */
export interface Provenance {
  source: string;
  recordedBy: string | null;
  recordedAt: string | null;
  ageDays: number | null;
  /** An allergy nobody confirmed, or a laboratory result nobody verified. Shown, and shown as such. */
  isUnverified: boolean;
}

export type MedicationSourceKind = 'Inpatient' | 'Outpatient' | 'Home';

export interface ProfileMedication {
  medicationOrderId: string;
  medicationName: string;
  dose: string;
  route: string;
  frequency: string;
  medicationSource: MedicationSourceKind | string;
  status: string;
  startDate: string;
  endDate: string | null;
  provenance: Provenance;
}

export interface ProfileAllergyDetail {
  id: string;
  allergen: string;
  category: string;
  severity: string;
  criticality: string;
  verificationStatus: string;
  reactionDescription: string;
  provenance: Provenance;
}

export interface ProfileLab {
  id: string;
  testName: string;
  numericResult: number | null;
  textResult: string | null;
  unit: string | null;
  referenceRange: string | null;
  abnormalFlag: boolean;
  criticalFlag: boolean;
  status: string;
  supersedesAnEarlierResult: boolean;
  provenance: Provenance;
}

export interface ProfileAdministrationHistory {
  id: string;
  status: string;
  administeredAt: string | null;
  recordedAt: string;
  notGivenReason: string | null;
}

export interface ProfileAdministration {
  id: string;
  medicationOrderId: string;
  medicationName: string;
  dose: string | null;
  route: string | null;
  scheduledAt: string;
  administeredAt: string | null;
  status: string;
  notGivenReason: string | null;
  /** A corrected row: the eMAR never rewrites an outcome, so the earlier row is in the history below. */
  wasCorrected: boolean;
  correctionHistory: ProfileAdministrationHistory[];
  provenance: Provenance;
}

export interface ProfileGap {
  section: string;
  message: string;
}

export interface MedicationProfileCompleteness {
  patientId: string;
  encounterId: string | null;
  admittedAt: string | null;
  homeMedications: ProfileMedication[];
  currentMedications: ProfileMedication[];
  allergies: ProfileAllergyDetail[];
  labs: ProfileLab[];
  administrations: ProfileAdministration[];
  /** Counted from collapsed events. Never the row count -- a correction is a second row. */
  dosesGiven: number;
  administrationRowsRead: number;
  gaps: ProfileGap[];
  generatedAt: string;
}

export type MedicationChangeKind = 'Continued' | 'Stopped' | 'Changed' | 'StartedInHospital' | 'NotReconciled';

export interface MedicationChange {
  medicationName: string;
  kind: MedicationChangeKind | string;
  atHome: ProfileMedication | null;
  now: ProfileMedication | null;
  decision: string | null;
  transition: string | null;
  decidedAt: string | null;
  decidedBy: string | null;
  decisionNotes: string | null;
  decisionWasAmended: boolean;
  /** The recorded decision and the chart do not agree. The row a pharmacist wants first. */
  discrepancy: string | null;
}

export interface MedicationChangesSinceAdmission {
  patientId: string;
  encounterId: string;
  admittedAt: string;
  changes: MedicationChange[];
  unreconciledCount: number;
  discrepancyCount: number;
  generatedAt: string;
}

export interface PatientMedicationProfile {
  patientId: string;
  patientName: string;
  patientMrn: string | null;
  dateOfBirth: string;
  flags: ProfileFlags;
  parameters: PatientParameters;
  pendingOrders: ProfilePendingOrder[];
  timeline: ProfileTimelinePage;
  kinds: string[];
  generatedAt: string;
}
