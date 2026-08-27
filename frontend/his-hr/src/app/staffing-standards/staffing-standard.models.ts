/** `name` must match the GreenLand.Domain.Entities.Hr.WorkloadMetricType enum member exactly -- the API sends/receives it as an integer (no string converter is configured). */
export const WORKLOAD_METRIC_TYPES = [
  { value: 1, name: 'PatientVolume', label: 'Patient Volume' },
  { value: 2, name: 'BedOccupancy', label: 'Bed Occupancy' },
  { value: 3, name: 'Admissions', label: 'Admissions' },
  { value: 4, name: 'ErVisits', label: 'ER Visits' },
  { value: 5, name: 'Surgeries', label: 'Surgeries' },
  { value: 6, name: 'Procedures', label: 'Procedures' },
  { value: 7, name: 'LabTests', label: 'Lab Tests' },
  { value: 8, name: 'ImagingStudies', label: 'Imaging Studies' },
  { value: 9, name: 'NursingHours', label: 'Nursing Hours' },
  { value: 10, name: 'PatientAcuity', label: 'Patient Acuity' },
  { value: 11, name: 'ServiceDemand', label: 'Service Demand' },
] as const;

export interface StaffingStandard {
  id: string;
  orgUnitId: string;
  orgUnitName: string;
  jobId: string;
  jobName: string;
  metricType: string;
  workloadUnitsPerStaff: number;
  effectiveFrom: string;
  effectiveTo: string | null;
  isActive: boolean;
  createdAt: string;
}

export interface CreateStaffingStandardRequest {
  orgUnitId: string;
  jobId: string;
  metricType: number;
  workloadUnitsPerStaff: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}

export interface UpdateStaffingStandardRequest {
  id: string;
  metricType: number;
  workloadUnitsPerStaff: number;
  effectiveFrom: string;
  effectiveTo: string | null;
}
