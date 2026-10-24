export interface VitalSigns {
  id: string;
  patientId: string;
  encounterId: string;
  recordedAt: string;
  temperatureCelsius: number | null;
  systolicBloodPressure: number | null;
  diastolicBloodPressure: number | null;
  heartRate: number | null;
  respiratoryRate: number | null;
  oxygenSaturation: number | null;
  weightKg: number | null;
  heightCm: number | null;
  bmi: number | null;
  painScore: number | null;
  bloodGlucose: number | null;
  consciousnessScore: string | null;
  notes: string | null;
  recordedBy: string;
  recordedByName: string | null;
  abnormalFlags: string[];
  consciousnessLevelItemId?: string | null;
  isOnSupplementalOxygen?: boolean | null;
  /** The reading this one corrects. */
  correctsVitalSignsId?: string | null;
  /** Set when the reading was withdrawn as entered in error; it no longer counts. */
  enteredInErrorAt?: string | null;
  enteredInErrorReason?: string | null;
}

export interface RecordVitalSignsRequest {
  patientId: string;
  encounterId: string;
  temperatureCelsius: number | null;
  systolicBloodPressure: number | null;
  diastolicBloodPressure: number | null;
  heartRate: number | null;
  respiratoryRate: number | null;
  oxygenSaturation: number | null;
  weightKg: number | null;
  heightCm: number | null;
  painScore: number | null;
  bloodGlucose: number | null;
  consciousnessScore: string | null;
  consciousnessLevelItemId?: string | null;
  notes: string | null;
}

/** A correction: the original is withdrawn with a coded reason and these values replace it. */
export interface CorrectVitalSignsRequest {
  reasonItemId: string;
  temperatureCelsius: number | null;
  systolicBloodPressure: number | null;
  diastolicBloodPressure: number | null;
  heartRate: number | null;
  respiratoryRate: number | null;
  oxygenSaturation: number | null;
  weightKg: number | null;
  heightCm: number | null;
  painScore: number | null;
  bloodGlucose: number | null;
  consciousnessScore: string | null;
  consciousnessLevelItemId: string | null;
  notes: string | null;
}
