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

export interface UpdateVitalSignsRequest {
  id: string;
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
  notes: string | null;
}
