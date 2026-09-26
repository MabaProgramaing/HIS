export type EncounterType =
  | 'Outpatient'
  | 'Emergency'
  | 'Inpatient'
  | 'Observation'
  | 'DaySurgery'
  | 'Telemedicine'
  | 'HomeCare'
  | 'Other';

export type EncounterStatus = 'Planned' | 'InProgress' | 'Completed' | 'Cancelled';

export type EncounterDispositionType =
  | 'Home'
  | 'HomeWithHomeHealth'
  | 'AdmittedAsInpatient'
  | 'TransferredToAnotherFacility'
  | 'SkilledNursingFacility'
  | 'AgainstMedicalAdvice'
  | 'LeftWithoutBeingSeen'
  | 'Expired'
  | 'Other';

export interface Encounter {
  id: string;
  patientId: string;
  encounterType: EncounterType;
  status: EncounterStatus;
  reason: string;
  chiefComplaint: string | null;
  startedAt: string;
  endedAt: string | null;
  facility: string;
  department: string | null;
  providerId: string | null;
  providerName: string | null;
  location: string | null;
  disposition: EncounterDispositionType | null;
  dispositionNotes: string | null;
  createdAt: string;
}

export interface OpenEncounterRequest {
  patientId: string;
  encounterType: EncounterType;
  /** Derived from the chosen visit-reason catalog entry rather than typed. */
  reason: string;
  facility: string;
  chiefComplaint: string | null;
  facilityItemId: string | null;
  /** Legacy free-text department; new callers send departmentItemId instead. */
  department: string | null;
  departmentItemId: string | null;
  providerId: string | null;
  location: string | null;
}

export const ENCOUNTER_TYPE_OPTIONS: EncounterType[] = [
  'Outpatient',
  'Emergency',
  'Inpatient',
  'Observation',
  'DaySurgery',
  'Telemedicine',
  'HomeCare',
  'Other',
];

export const ENCOUNTER_DISPOSITION_OPTIONS: EncounterDispositionType[] = [
  'Home',
  'HomeWithHomeHealth',
  'AdmittedAsInpatient',
  'TransferredToAnotherFacility',
  'SkilledNursingFacility',
  'AgainstMedicalAdvice',
  'LeftWithoutBeingSeen',
  'Expired',
  'Other',
];

export interface OpenEncounterBoardItem {
  id: string;
  patientId: string;
  patientFirstName: string;
  patientLastName: string;
  mrn: string;
  encounterType: string;
  reason: string;
  facility: string;
  startedAt: string;
  departmentItemId: string | null;
  departmentName: string | null;
  providerId: string | null;
}
