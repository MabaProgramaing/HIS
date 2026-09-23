/** What a clean-room reading measured (spec §34; HIS-112). */
export type EnvironmentalParameter =
  | 'TemperatureCelsius'
  | 'RelativeHumidityPercent'
  | 'DifferentialPressurePascals'
  | 'ParticleCount05Micron'
  | 'ParticleCount5Micron'
  | 'AirChangesPerHour';

/** Every parameter, in the order a pharmacist reads the gauges. */
export const ENVIRONMENTAL_PARAMETERS: readonly EnvironmentalParameter[] = [
  'TemperatureCelsius',
  'RelativeHumidityPercent',
  'DifferentialPressurePascals',
  'ParticleCount05Micron',
  'ParticleCount5Micron',
  'AirChangesPerHour',
];

/** What a pharmacist decided about the batches an excursion covered. */
export type EnvironmentalExcursionDecision = 'Pending' | 'Released' | 'Quarantined';

/** The status a swept batch was in when the sweep found it. */
export type PreparationStatus = 'AwaitingCheck' | 'Released' | 'Rejected' | 'Quarantined' | 'Destroyed';

export interface EnvironmentalLimit {
  id: string;
  parameter: EnvironmentalParameter;
  minimum: number | null;
  maximum: number | null;
}

export interface CleanRoomWorkArea {
  id: string;
  pharmacyLocationId: string;
  pharmacyLocationName: string;
  code: string;
  nameEn: string;
  nameAr: string | null;
  isoClass: number | null;
  readingValidityMinutes: number;
  blocksReleaseWithoutReading: boolean;
  isActive: boolean;
  lastReadingAt: string | null;
  lastReadingWithinLimits: boolean | null;
  hasOpenExcursion: boolean;
  limits: EnvironmentalLimit[];
}

export interface EnvironmentalReadingValue {
  parameter: EnvironmentalParameter;
  value: number;
  isBreach: boolean;
  minimum: number | null;
  maximum: number | null;
}

export interface EnvironmentalReading {
  id: string;
  cleanRoomWorkAreaId: string;
  workAreaCode: string;
  recordedAt: string;
  recordedByUserId: string;
  recordedByName: string | null;
  isWithinLimits: boolean;
  notes: string | null;
  values: EnvironmentalReadingValue[];
}

export interface EnvironmentalExcursionPreparation {
  id: string;
  compoundedPreparationId: string;
  batchNumber: string;
  statusAtSweep: PreparationStatus;
  currentStatus: PreparationStatus;
  wasQuarantined: boolean;
}

export interface EnvironmentalExcursion {
  id: string;
  cleanRoomWorkAreaId: string;
  workAreaCode: string;
  workAreaName: string;
  excursionNumber: string;
  startedAt: string;
  endedAt: string | null;
  decision: EnvironmentalExcursionDecision;
  decidedByUserId: string | null;
  decidedByName: string | null;
  decidedAt: string | null;
  decisionNotes: string | null;
  preparations: EnvironmentalExcursionPreparation[];
}

/** What recording a reading did beyond storing it. */
export interface EnvironmentalReadingOutcome {
  readingId: string;
  isWithinLimits: boolean;
  openedExcursionId: string | null;
  closedExcursionId: string | null;
  excursionNumber: string | null;
  preparationsSwept: number;
}

export interface RecordReadingRequest {
  workAreaId: string;
  values: { parameter: EnvironmentalParameter; value: number }[];
  notes?: string | null;
}

export interface ExcursionDecisionRequest {
  decision: EnvironmentalExcursionDecision;
  reasonItemId?: string | null;
  notes?: string | null;
}
