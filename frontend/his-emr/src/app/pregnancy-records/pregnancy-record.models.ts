export type PregnancyStatus = 'Active' | 'Delivered' | 'MiscarriedOrLost' | 'Terminated';

export interface PregnancyRecord {
  id: string;
  patientId: string;
  lastMenstrualPeriodDate: string | null;
  estimatedDueDate: string;
  gravidity: number;
  parity: number;
  status: PregnancyStatus;
  concludedDate: string | null;
  outcome: string | null;
  notes: string | null;
  createdAt: string;
}

export interface CreatePregnancyRecordRequest {
  patientId: string;
  estimatedDueDate: string;
  gravidity: number;
  parity: number;
  lastMenstrualPeriodDate: string | null;
  notes: string | null;
}

export const PREGNANCY_CONCLUDE_STATUS_OPTIONS: PregnancyStatus[] = ['Delivered', 'MiscarriedOrLost', 'Terminated'];

export type LaborStatus = 'Active' | 'Delivered' | 'Cancelled';

export interface LaborObservation {
  id: string;
  observedAt: string;
  cervicalDilationCm: number | null;
  descentFifthsPalpable: number | null;
  fetalHeartRate: number | null;
  contractionsPerTenMinutes: number | null;
  contractionDurationSeconds: number | null;
  liquor: string | null;
  mouldingGrade: number | null;
  maternalPulse: number | null;
  maternalSystolicBp: number | null;
  maternalDiastolicBp: number | null;
  maternalTemperatureCelsius: number | null;
  notes: string | null;
  recordedByName: string | null;
}

export interface Newborn {
  id: string;
  birthOrder: number;
  sex: string;
  outcome: string;
  birthWeightGrams: number | null;
  apgarAt1Minute: number | null;
  apgarAt5Minutes: number | null;
  apgarAt10Minutes: number | null;
  resuscitationRequired: boolean;
  newbornPatientId: string | null;
  notes: string | null;
}

export interface Delivery {
  id: string;
  deliveredAt: string;
  mode: string;
  perineum: string;
  placentaComplete: boolean | null;
  estimatedBloodLossMl: number | null;
  attendedByName: string | null;
  notes: string | null;
  newborns: Newborn[];
}

export interface LaborEpisode {
  id: string;
  pregnancyRecordId: string;
  startedAt: string;
  membranesRupturedAt: string | null;
  status: LaborStatus;
  cancelledReason: string | null;
  observations: LaborObservation[];
  delivery: Delivery | null;
}

export interface RecordLaborObservationRequest {
  observedAt: string | null;
  cervicalDilationCm: number | null;
  descentFifthsPalpable: number | null;
  fetalHeartRate: number | null;
  contractionsPerTenMinutes: number | null;
  contractionDurationSeconds: number | null;
  liquor: string | null;
  mouldingGrade: number | null;
  maternalPulse: number | null;
  maternalSystolicBp: number | null;
  maternalDiastolicBp: number | null;
  maternalTemperatureCelsius: number | null;
  notes: string | null;
}

export interface NewbornInput {
  sex: string;
  outcome: string;
  birthWeightGrams: number | null;
  apgarAt1Minute: number | null;
  apgarAt5Minutes: number | null;
  apgarAt10Minutes: number | null;
  resuscitationRequired: boolean;
  notes: string | null;
}

export interface RecordDeliveryRequest {
  deliveredAt: string | null;
  mode: string;
  perineum: string;
  placentaComplete: boolean | null;
  estimatedBloodLossMl: number | null;
  notes: string | null;
  newborns: NewbornInput[];
}

export const DELIVERY_MODE_OPTIONS = [
  { label: 'Spontaneous vaginal', value: 'SpontaneousVaginal' },
  { label: 'Vacuum assisted', value: 'VacuumAssisted' },
  { label: 'Forceps assisted', value: 'ForcepsAssisted' },
  { label: 'Elective caesarean', value: 'ElectiveCaesarean' },
  { label: 'Emergency caesarean', value: 'EmergencyCaesarean' },
  { label: 'Vaginal breech', value: 'VaginalBreech' },
];

export const PERINEUM_OPTIONS = [
  { label: 'Intact', value: 'Intact' },
  { label: 'First-degree tear', value: 'FirstDegreeTear' },
  { label: 'Second-degree tear', value: 'SecondDegreeTear' },
  { label: 'Third-degree tear', value: 'ThirdDegreeTear' },
  { label: 'Fourth-degree tear', value: 'FourthDegreeTear' },
  { label: 'Episiotomy', value: 'Episiotomy' },
];

export const LIQUOR_OPTIONS = [
  { label: 'Membranes intact', value: 'MembranesIntact' },
  { label: 'Clear', value: 'Clear' },
  { label: 'Meconium stained', value: 'MeconiumStained' },
  { label: 'Blood stained', value: 'BloodStained' },
  { label: 'Absent', value: 'Absent' },
];

export const NEWBORN_SEX_OPTIONS = [
  { label: 'Female', value: 'Female' },
  { label: 'Male', value: 'Male' },
];

export const BIRTH_OUTCOME_OPTIONS = [
  { label: 'Live birth', value: 'LiveBirth' },
  { label: 'Stillbirth', value: 'Stillbirth' },
];
