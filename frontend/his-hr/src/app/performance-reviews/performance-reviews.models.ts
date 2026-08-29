/** `name` must match the GreenLand.Domain.Entities.Hr.PerformanceReviewType enum member exactly -- the API returns
 * ReviewType.ToString(). `translationKey` maps to `performanceReviews.types.*` in the i18n catalogs. */
export const PERFORMANCE_REVIEW_TYPES = [
  { value: 0, name: 'Probation', translationKey: 'probation' },
  { value: 1, name: 'Monthly', translationKey: 'monthly' },
  { value: 2, name: 'Quarterly', translationKey: 'quarterly' },
  { value: 3, name: 'MidYear', translationKey: 'midYear' },
  { value: 4, name: 'Annual', translationKey: 'annual' },
  { value: 5, name: 'Clinical', translationKey: 'clinical' },
  { value: 6, name: 'ThreeSixtyFeedback', translationKey: 'threeSixtyFeedback' },
  { value: 7, name: 'Project', translationKey: 'project' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PerformanceReviewStatus enum member exactly -- the API
 * returns Status.ToString(). `translationKey` maps to `performanceReviews.statuses.*` in the i18n catalogs. */
export const PERFORMANCE_REVIEW_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'SelfReview', translationKey: 'selfReview' },
  { name: 'InProgress', translationKey: 'inProgress' },
  { name: 'Calibration', translationKey: 'calibration' },
  { name: 'Submitted', translationKey: 'submitted' },
  { name: 'Acknowledged', translationKey: 'acknowledged' },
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
  selfGoalsScore: number | null;
  selfCompetenciesScore: number | null;
  selfBehaviorScore: number | null;
  selfAttendanceScore: number | null;
  selfAssessmentComments: string | null;
  selfAssessmentSkipped: boolean;
  selfAssessmentSubmittedAt: string | null;
  calibrationCompletedAt: string | null;
}

export interface SelfAssessmentRequest {
  selfGoalsScore: number;
  selfCompetenciesScore: number;
  selfBehaviorScore: number;
  selfAttendanceScore: number;
  selfComments: string | null;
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
