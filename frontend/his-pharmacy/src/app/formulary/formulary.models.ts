import { FormularyStatus } from '../medications/medication.models';

export type FormularyRestrictionType =
  | 'Specialty'
  | 'Indication'
  | 'PatientType'
  | 'PharmacyLocation'
  | 'PrescriberPrivilege'
  | 'AntimicrobialStewardship'
  | 'ApprovalRequired'
  | 'AgeRange';

export interface FormularyRestriction {
  id: string;
  restrictionType: FormularyRestrictionType;
  specialtyItemId: string | null;
  specialtyName: string | null;
  indicationDiagnosisId: string | null;
  indicationName: string | null;
  pharmacyLocationId: string | null;
  pharmacyLocationName: string | null;
  requiredPrivilegeCode: string | null;
  patientTypeItemId: string | null;
  patientTypeName: string | null;
  minimumAgeYears: number | null;
  maximumAgeYears: number | null;
  notes: string | null;
  isActive: boolean;
}

export interface FormularyEntry {
  id: string;
  medicationConceptId: string;
  medicationCode: string;
  medicationGenericName: string;
  medicationStrength: string | null;
  status: FormularyStatus;
  effectiveFrom: string;
  effectiveTo: string | null;
  version: number;
  supersedesEntryId: string | null;
  requiresApproval: boolean;
  reviewDate: string | null;
  decisionReference: string | null;
  rationaleNotes: string | null;
  decidedByUserId: string | null;
  decidedOn: string | null;
  isInForce: boolean;
  restrictions: FormularyRestriction[];
}

export interface FormularyRestrictionInput {
  restrictionType: FormularyRestrictionType;
  specialtyItemId: string | null;
  indicationDiagnosisId: string | null;
  pharmacyLocationId: string | null;
  requiredPrivilegeCode: string | null;
  patientTypeItemId: string | null;
  minimumAgeYears: number | null;
  maximumAgeYears: number | null;
  notes: string | null;
}

export interface RecordFormularyDecisionRequest {
  medicationConceptId: string;
  status: FormularyStatus;
  effectiveFrom: string;
  requiresApproval: boolean;
  reviewDate: string | null;
  decisionReference: string | null;
  rationaleNotes: string | null;
  restrictions: FormularyRestrictionInput[];
}

export type MedicationAlternativeType = 'Generic' | 'Brand' | 'TherapeuticInterchange' | 'ShortageSubstitute';

export interface MedicationAlternative {
  id: string;
  medicationConceptId: string;
  medicationGenericName: string;
  alternativeConceptId: string;
  alternativeCode: string;
  alternativeGenericName: string;
  alternativeStrength: string | null;
  alternativeType: MedicationAlternativeType;
  rank: number;
  requiresPrescriberApproval: boolean;
  alternativeFormularyStatus: FormularyStatus | null;
  notes: string | null;
  isActive: boolean;
}

export interface SaveMedicationAlternativeRequest {
  medicationConceptId: string;
  alternativeConceptId: string;
  alternativeType: MedicationAlternativeType;
  rank: number;
  requiresPrescriberApproval: boolean;
  notes: string | null;
}

/** Where an agenda item stands at the meeting it was tabled for (spec §6; HIS-117). */
export type CommitteeAgendaItemStatus = 'Pending' | 'Decided' | 'Deferred' | 'Withdrawn';

/** A committee's real decision space: wider than approve/reject. */
export type CommitteeDecisionOutcome = 'Approved' | 'Rejected' | 'Deferred' | 'ConditionallyApproved';

export type PharmacyAuthorizationKind =
  | 'NonFormulary'
  | 'RestrictedMedication'
  | 'FormularyChange'
  | 'EmergencyOverride';

export type PharmacyAuthorizationStatus =
  | 'Draft'
  | 'Submitted'
  | 'PendingExternalApproval'
  | 'Approved'
  | 'Rejected'
  | 'Returned'
  | 'Cancelled';

export type CommitteeMeetingStatus = 'Scheduled' | 'Held' | 'Cancelled';

export interface FormularyAgendaItem {
  id: string;
  committeeMeetingId: string;
  pharmacyAuthorizationRequestId: string;
  title: string;
  displayOrder: number;
  status: CommitteeAgendaItemStatus;
  committeeDecisionId: string | null;
  notes: string | null;
  medicationConceptId: string | null;
  medicationName: string | null;
  requestKind: PharmacyAuthorizationKind;
  requestStatus: PharmacyAuthorizationStatus;
  requestedFormularyStatus: FormularyStatus | null;
  rationaleNote: string | null;
  decisionSummary: string | null;
  decisionOutcome: CommitteeDecisionOutcome | null;
  decidedAt: string | null;
}

export interface FormularyCommitteeMeeting {
  id: string;
  committeeId: string;
  committeeName: string;
  scheduledAt: string;
  status: CommitteeMeetingStatus;
  quorumRequired: number;
  agendaItemCount: number;
  openAgendaItemCount: number;
  hasMinutes: boolean;
  agenda: FormularyAgendaItem[];
}

export interface CommitteeDecisionRequest {
  outcome: CommitteeDecisionOutcome;
  decisionSummary: string;
  status: FormularyStatus | null;
  effectiveFrom: string | null;
  requiresApproval: boolean;
  reviewDate: string | null;
  rationaleNotes: string | null;
}
