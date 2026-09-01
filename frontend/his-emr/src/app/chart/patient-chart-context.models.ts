export interface PatientChartEncounter {
  id: string;
  encounterType: string;
  status: string;
  startedAt: string;
  facility: string;
  department: string | null;
  location: string | null;
  reason: string;
  providerId: string | null;
  providerName: string | null;
  departmentItemId: string | null;
  /** Catalog code (ORTHO, PHYSIO, ...) -- what the chart keys its clinical-area profile off. */
  departmentCode: string | null;
  departmentNameEn: string | null;
  departmentNameAr: string | null;
}

export interface PatientChartAdmission {
  id: string;
  status: string;
  admissionType: string;
  wardName: string;
  roomCode: string;
  bedCode: string;
  admittedAt: string;
  plannedDischargeAt: string | null;
  responsibleProviderId: string;
  responsibleProviderName: string | null;
  admittingDiagnosis: string | null;
}

export interface PatientChartAllergy {
  id: string;
  allergen: string;
  category: string;
  severity: string;
  criticality: string;
  reactionDescription: string;
}

export interface PatientChartContext {
  patientId: string;
  currentEncounter: PatientChartEncounter | null;
  currentAdmission: PatientChartAdmission | null;
  activeAllergies: PatientChartAllergy[];
  activeAlertCount: number;
  criticalAlertCount: number;
  unacknowledgedCriticalResultCount: number;
  isolationRequired: boolean;
  isolationReason: string | null;
  latestTriageAcuity: number | null;
}

/** Whole days since admission, the "length of stay" clinicians quote on rounds. */
export function lengthOfStayDays(admittedAt: string): number {
  const admitted = new Date(admittedAt).getTime();
  return Math.max(0, Math.floor((Date.now() - admitted) / 86_400_000));
}
