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
