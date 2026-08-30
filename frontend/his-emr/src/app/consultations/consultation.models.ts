export type ConsultationPriority = 'Routine' | 'Urgent' | 'Stat';
export type ConsultationStatus = 'Requested' | 'Accepted' | 'Completed' | 'Declined' | 'Cancelled';

export interface Consultation {
  id: string;
  patientId: string;
  encounterId: string;
  referralId: string | null;
  requestingProviderId: string;
  requestedSpecialty: string;
  clinicalQuestion: string;
  priority: ConsultationPriority;
  consultantId: string | null;
  response: string | null;
  recommendations: string | null;
  followUpInstructions: string | null;
  status: ConsultationStatus;
  requestedAt: string;
  respondedAt: string | null;
  createdAt: string;
}

export interface RequestConsultationRequest {
  patientId: string;
  encounterId: string;
  requestedSpecialty: string | null;
  clinicalQuestion: string;
  priority: ConsultationPriority;
  referralId: string | null;
  requestedSpecialtyItemId?: string | null;
}

export const CONSULTATION_PRIORITY_OPTIONS: ConsultationPriority[] = ['Routine', 'Urgent', 'Stat'];

/** A consultation still awaiting a consultant response (spec §58). */
export interface PendingConsultationWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  requestedSpecialty: string;
  clinicalQuestion: string;
  priority: string;
  status: string;
  requestingProviderId: string;
  requestingProviderName: string | null;
  requestedAt: string;
}
