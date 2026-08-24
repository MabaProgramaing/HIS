/** `name` must match the GreenLand.Domain.Entities.Hr.ProbationReviewType enum member exactly. */
export const PROBATION_REVIEW_TYPES = [
  { value: 0, name: 'Initial', label: 'Initial Review' },
  { value: 1, name: 'Day30', label: '30-Day Review' },
  { value: 2, name: 'Day60', label: '60-Day Review' },
  { value: 3, name: 'Day90', label: '90-Day Review' },
  { value: 4, name: 'Final', label: 'Final Decision' },
  { value: 5, name: 'Custom', label: 'Custom Review' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.ProbationOutcome enum member exactly. */
export const PROBATION_OUTCOMES = [
  { value: 0, name: 'ConfirmEmployment', label: 'Confirm Employment' },
  { value: 1, name: 'ExtendProbation', label: 'Extend Probation' },
  { value: 2, name: 'ImprovementPlan', label: 'Improvement Plan' },
  { value: 3, name: 'TerminateEmployment', label: 'Terminate Employment' },
] as const;

export interface ProbationReview {
  id: string;
  reviewType: string;
  reviewDate: string;
  reviewerId: string;
  reviewerName: string;
  rating: number | null;
  notes: string | null;
  outcome: string | null;
  createdAt: string;
}

export interface ProbationRecordSummary {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  startDate: string;
  periodMonths: number;
  currentEndDate: string;
  extensionCount: number;
  status: string;
  createdAt: string;
}

export interface ProbationRecordDetail extends ProbationRecordSummary {
  contractId: string | null;
  reviews: ProbationReview[];
}

export interface RecordProbationReviewRequest {
  reviewType: number;
  reviewDate: string;
  reviewerId: string;
  rating: number | null;
  notes: string | null;
  outcome: number | null;
  newEndDate: string | null;
}
