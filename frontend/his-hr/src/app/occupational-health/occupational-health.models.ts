export const OCCUPATIONAL_ASSESSMENT_TYPES = [
  { value: 0, label: 'Pre-Employment Medical' },
  { value: 1, label: 'Periodic Examination' },
  { value: 2, label: 'Return to Work' },
  { value: 3, label: 'Fitness for Duty Review' },
  { value: 4, label: 'Other' },
] as const;

export const FITNESS_FOR_WORK_STATUSES = [
  { value: 0, label: 'Fit' },
  { value: 1, label: 'Unfit' },
  { value: 2, label: 'Restricted' },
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
