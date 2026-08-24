/** `name` must match the GreenLand.Domain.Entities.Hr.PerformanceReviewType enum member exactly. */
export const PERFORMANCE_REVIEW_TYPES = [
  { value: 0, name: 'Probation', label: 'Probation' },
  { value: 1, name: 'Monthly', label: 'Monthly' },
  { value: 2, name: 'Quarterly', label: 'Quarterly' },
  { value: 3, name: 'MidYear', label: 'Mid-Year' },
  { value: 4, name: 'Annual', label: 'Annual' },
  { value: 5, name: 'Clinical', label: 'Clinical' },
  { value: 6, name: 'ThreeSixtyFeedback', label: '360 Feedback' },
  { value: 7, name: 'Project', label: 'Project' },
] as const;

export interface PerformanceReview {
  id: string;
  employeeId: string;
  employeeName: string;
  cycleId: string;
  cycleName: string;
  reviewerId: string;
  reviewerName: string;
  reviewType: string;
  periodStart: string;
  periodEnd: string;
  status: string;
  goalsScore: number | null;
  competenciesScore: number | null;
  behaviorScore: number | null;
  attendanceScore: number | null;
  overallScore: number | null;
  managerComments: string | null;
  employeeComments: string | null;
  submittedAt: string | null;
  acknowledgedAt: string | null;
  createdAt: string;
}

export interface CreatePerformanceReviewRequest {
  employeeId: string;
  cycleId: string;
  reviewerId: string;
  reviewType: number;
  periodStart: string;
  periodEnd: string;
}

export interface RecordReviewScoresRequest {
  goalsScore: number;
  competenciesScore: number;
  behaviorScore: number;
  attendanceScore: number;
  managerComments: string | null;
}
