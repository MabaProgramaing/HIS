/** `name` must match the GreenLand.Domain.Entities.Hr.WorkloadMetricType enum member exactly -- the API sends/receives it as an integer (no string converter is configured).
 * `translationKey` maps to `staffingStandards.metricTypes.*` in the i18n catalogs. */
export const WORKLOAD_METRIC_TYPES = [
  { value: 1, name: 'PatientVolume', translationKey: 'patientVolume' },
  { value: 2, name: 'BedOccupancy', translationKey: 'bedOccupancy' },
  { value: 3, name: 'Admissions', translationKey: 'admissions' },
  { value: 4, name: 'ErVisits', translationKey: 'erVisits' },
  { value: 5, name: 'Surgeries', translationKey: 'surgeries' },
  { value: 6, name: 'Procedures', translationKey: 'procedures' },
  { value: 7, name: 'LabTests', translationKey: 'labTests' },
  { value: 8, name: 'ImagingStudies', translationKey: 'imagingStudies' },
  { value: 9, name: 'NursingHours', translationKey: 'nursingHours' },
  { value: 10, name: 'PatientAcuity', translationKey: 'patientAcuity' },
  { value: 11, name: 'ServiceDemand', translationKey: 'serviceDemand' },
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
