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
  location: string | null;
  createdAt: string;
}

export interface OpenEncounterRequest {
  patientId: string;
  encounterType: EncounterType;
  reason: string;
  facility: string;
  chiefComplaint: string | null;
  department: string | null;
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
