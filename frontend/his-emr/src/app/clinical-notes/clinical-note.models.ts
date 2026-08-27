export type ClinicalNoteType =
  | 'SOAPNote'
  | 'HistoryAndPhysical'
  | 'ProgressNote'
  | 'ConsultationNote'
  | 'FollowUpNote'
  | 'NursingNote'
  | 'ProcedureNote'
  | 'OperativeNote'
  | 'EmergencyNote'
  | 'DischargeSummary'
  | 'TransferNote'
  | 'AdmissionNote'
  | 'SpecialistNote';

export type ClinicalNoteStatus = 'Draft' | 'Completed' | 'Signed' | 'Cosigned' | 'Amended' | 'Corrected' | 'EnteredInError';

export type ClinicalNoteAmendmentType = 'Addendum' | 'Correction';

export interface ClinicalNoteAmendment {
  id: string;
  amendmentType: ClinicalNoteAmendmentType;
  amendedText: string;
  reason: string;
  amendedBy: string;
  amendedAt: string;
}

export interface ClinicalNote {
  id: string;
  patientId: string;
  encounterId: string;
  noteType: ClinicalNoteType;
  templateVersionId: string | null;
  title: string;
  noteText: string;
  structuredDataJson: string | null;
  status: ClinicalNoteStatus;
  author: string;
  authoredAt: string;
  signedBy: string | null;
  signedAt: string | null;
  cosignedBy: string | null;
  cosignedAt: string | null;
  enteredInErrorReason: string | null;
  amendments: ClinicalNoteAmendment[];
}

export interface ClinicalNoteSummary {
  id: string;
  patientId: string;
  encounterId: string;
  noteType: ClinicalNoteType;
  title: string;
  status: ClinicalNoteStatus;
  author: string;
  authoredAt: string;
}

export interface CreateClinicalNoteDraftRequest {
  patientId: string;
  encounterId: string;
  noteType: ClinicalNoteType;
  title: string;
  noteText: string;
  templateVersionId: string | null;
  structuredDataJson: string | null;
}

export interface UpdateClinicalNoteDraftRequest {
  id: string;
  title: string;
  noteText: string;
  structuredDataJson: string | null;
}

export interface AmendClinicalNoteRequest {
  amendmentType: ClinicalNoteAmendmentType;
  amendedText: string;
  reason: string;
}

export const CLINICAL_NOTE_TYPE_OPTIONS: ClinicalNoteType[] = [
  'SOAPNote',
  'HistoryAndPhysical',
  'ProgressNote',
  'ConsultationNote',
  'FollowUpNote',
  'NursingNote',
  'ProcedureNote',
  'OperativeNote',
  'EmergencyNote',
  'DischargeSummary',
  'TransferNote',
  'AdmissionNote',
  'SpecialistNote',
];

/** A note written but not yet signed, on the cross-patient documentation worklist (spec §58). */
export interface UnsignedNoteWorklistItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  noteType: ClinicalNoteType;
  title: string;
  status: ClinicalNoteStatus;
  authorId: string;
  authorName: string | null;
  authoredAt: string;
}
