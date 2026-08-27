export type ReferralUrgency = 'Routine' | 'Urgent' | 'Stat';
export type ReferralType = 'Internal' | 'External';
export type ReferralDirection = 'Outgoing' | 'Incoming';
export type ReferralStatus = 'Pending' | 'Accepted' | 'Completed' | 'Declined' | 'Cancelled';

export interface Referral {
  id: string;
  patientId: string;
  encounterId: string;
  referringProviderId: string;
  receivingProviderId: string | null;
  specialty: string;
  reason: string;
  urgency: ReferralUrgency;
  diagnosisId: string | null;
  supportingNotes: string | null;
  referralType: ReferralType;
  direction: ReferralDirection;
  status: ReferralStatus;
  outcome: string | null;
  referredAt: string;
  createdAt: string;
}

export interface CreateReferralRequest {
  patientId: string;
  encounterId: string;
  specialty: string | null;
  reason: string | null;
  urgency: ReferralUrgency;
  referralType: ReferralType;
  direction: ReferralDirection;
  receivingProviderId: string | null;
  diagnosisId: string | null;
  supportingNotes: string | null;
  specialtyItemId?: string | null;
  reasonItemId?: string | null;
}

export const REFERRAL_URGENCY_OPTIONS: ReferralUrgency[] = ['Routine', 'Urgent', 'Stat'];
export const REFERRAL_TYPE_OPTIONS: ReferralType[] = ['Internal', 'External'];
export const REFERRAL_DIRECTION_OPTIONS: ReferralDirection[] = ['Outgoing', 'Incoming'];

export interface PendingReferralWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  specialty: string;
  reason: string;
  urgency: string;
  direction: string;
  referredAt: string;
}
