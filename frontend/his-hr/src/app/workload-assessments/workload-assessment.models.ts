/** One optional workload metric field on a WorkloadAssessment, paired with its translation key for the form/table.
 * `translationKey` maps to `workloadAssessments.metricFields.*` in the i18n catalogs. */
export const WORKLOAD_ASSESSMENT_METRIC_FIELDS = [
  { key: 'patientVolume', translationKey: 'patientVolume' },
  { key: 'bedOccupancy', translationKey: 'bedOccupancy' },
  { key: 'admissions', translationKey: 'admissions' },
  { key: 'erVisits', translationKey: 'erVisits' },
  { key: 'surgeries', translationKey: 'surgeries' },
  { key: 'procedures', translationKey: 'procedures' },
  { key: 'labTests', translationKey: 'labTests' },
  { key: 'imagingStudies', translationKey: 'imagingStudies' },
  { key: 'nursingHours', translationKey: 'nursingHours' },
  { key: 'patientAcuityScore', translationKey: 'patientAcuityScore' },
  { key: 'serviceDemandIndex', translationKey: 'serviceDemandIndex' },
] as const;

export interface WorkloadAssessment {
  id: string;
  orgUnitId: string;
  orgUnitName: string;
  periodStart: string;
  periodEnd: string;
  patientVolume: number | null;
  bedOccupancy: number | null;
  admissions: number | null;
  erVisits: number | null;
  surgeries: number | null;
  procedures: number | null;
  labTests: number | null;
  imagingStudies: number | null;
  nursingHours: number | null;
  patientAcuityScore: number | null;
  serviceDemandIndex: number | null;
  notes: string | null;
  createdAt: string;
}

export interface WorkloadAssessmentMetrics {
  patientVolume: number | null;
  bedOccupancy: number | null;
  admissions: number | null;
  erVisits: number | null;
  surgeries: number | null;
  procedures: number | null;
  labTests: number | null;
  imagingStudies: number | null;
  nursingHours: number | null;
  patientAcuityScore: number | null;
  serviceDemandIndex: number | null;
}

export interface CreateWorkloadAssessmentRequest extends WorkloadAssessmentMetrics {
  orgUnitId: string;
  periodStart: string;
  periodEnd: string;
  notes: string | null;
}

export interface UpdateWorkloadAssessmentRequest extends WorkloadAssessmentMetrics {
  id: string;
  notes: string | null;
}

export interface RequiredStaffingRow {
  staffingStandardId: string;
  jobId: string;
  jobName: string;
  metricType: string;
  metricValue: number;
  workloadUnitsPerStaff: number;
  requiredHeadcount: number;
  currentFilledHeadcount: number;
  shortfallOrSurplus: number;
}

export interface RequiredStaffingForAssessment {
  workloadAssessmentId: string;
  orgUnitId: string;
  orgUnitName: string;
  periodStart: string;
  periodEnd: string;
  rows: RequiredStaffingRow[];
}
