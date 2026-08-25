/** One optional workload metric field on a WorkloadAssessment, paired with its label for the form/table. */
export const WORKLOAD_ASSESSMENT_METRIC_FIELDS = [
  { key: 'patientVolume', label: 'Patient Volume' },
  { key: 'bedOccupancy', label: 'Bed Occupancy' },
  { key: 'admissions', label: 'Admissions' },
  { key: 'erVisits', label: 'ER Visits' },
  { key: 'surgeries', label: 'Surgeries' },
  { key: 'procedures', label: 'Procedures' },
  { key: 'labTests', label: 'Lab Tests' },
  { key: 'imagingStudies', label: 'Imaging Studies' },
  { key: 'nursingHours', label: 'Nursing Hours' },
  { key: 'patientAcuityScore', label: 'Patient Acuity Score' },
  { key: 'serviceDemandIndex', label: 'Service Demand Index' },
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
