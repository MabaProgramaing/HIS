/** `name` must match the GreenLand.Domain.Entities.Hr.OccupationalAssessmentType enum member exactly -- the API returns the type as ToString().
 * `translationKey` maps to `occupationalHealth.assessmentTypes.*` in the i18n catalogs. */
export const OCCUPATIONAL_ASSESSMENT_TYPES = [
  { value: 0, name: 'PreEmploymentMedical', translationKey: 'preEmploymentMedical' },
  { value: 1, name: 'PeriodicExamination', translationKey: 'periodicExamination' },
  { value: 2, name: 'ReturnToWork', translationKey: 'returnToWork' },
  { value: 3, name: 'FitnessForDutyReview', translationKey: 'fitnessForDutyReview' },
  { value: 4, name: 'Other', translationKey: 'other' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.FitnessForWorkStatus enum member exactly -- the API returns the status as ToString().
 * `translationKey` maps to `occupationalHealth.fitnessStatuses.*` in the i18n catalogs. */
export const FITNESS_FOR_WORK_STATUSES = [
  { value: 0, name: 'Fit', translationKey: 'fit' },
  { value: 1, name: 'Unfit', translationKey: 'unfit' },
  { value: 2, name: 'Restricted', translationKey: 'restricted' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.OccupationalHealthAssessmentStatus enum member exactly -- the API returns the status as ToString().
 * `translationKey` maps to `occupationalHealth.assessmentStatuses.*` in the i18n catalogs. */
export const OCCUPATIONAL_HEALTH_ASSESSMENT_STATUSES = [
  { name: 'Scheduled', translationKey: 'scheduled' },
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

export interface OccupationalHealthAssessment {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  assessmentType: string;
  scheduledDate: string;
  notes: string | null;
  status: string;
  conductedBy: string | null;
  fitnessStatus: string | null;
  restrictionDetails: string | null;
  restrictionStartDate: string | null;
  restrictionEndDate: string | null;
  nextAssessmentDueDate: string | null;
  completedAt: string | null;
  cancelledAt: string | null;
  cancellationReason: string | null;
  createdAt: string;
}

export interface ScheduleOccupationalHealthAssessmentRequest {
  employeeId: string;
  assessmentType: number;
  scheduledDate: string;
  notes: string | null;
}
