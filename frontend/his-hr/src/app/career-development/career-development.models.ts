/** `name` must match the GreenLand.Domain.Entities.Hr.CareerDevelopmentPlanStatus enum member exactly.
 * `translationKey` maps to `careerDevelopment.statuses.*` in the i18n catalogs. */
export const CAREER_DEVELOPMENT_PLAN_STATUSES = [
  { name: 'Active', translationKey: 'active' },
  { name: 'Achieved', translationKey: 'achieved' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.DevelopmentActivityStatus enum member exactly.
 * `translationKey` maps to `careerDevelopment.activityStatuses.*` in the i18n catalogs. */
export const DEVELOPMENT_ACTIVITY_STATUSES = [
  { name: 'Planned', translationKey: 'planned' },
  { name: 'InProgress', translationKey: 'inProgress' },
  { name: 'Completed', translationKey: 'completed' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.CompetencyAssessmentResult enum member exactly
 * (or the literal "NotAssessed" the API returns when the employee has no assessment on file).
 * `translationKey` maps to `careerDevelopment.competencyStatuses.*` in the i18n catalogs. */
export const COMPETENCY_ASSESSMENT_STATUSES = [
  { name: 'NotAssessed', translationKey: 'notAssessed' },
  { name: 'InTraining', translationKey: 'inTraining' },
  { name: 'Competent', translationKey: 'competent' },
  { name: 'NeedsImprovement', translationKey: 'needsImprovement' },
  { name: 'Failed', translationKey: 'failed' },
  { name: 'Expired', translationKey: 'expired' },
] as const;

export interface DevelopmentActivity {
  id: string;
  planId: string;
  description: string;
  trainingCourseId: string | null;
  targetDate: string;
  status: string;
  completedAt: string | null;
  createdAt: string;
}

export interface CareerDevelopmentPlan {
  id: string;
  employeeId: string;
  employeeName: string;
  careerGoal: string;
  targetPositionId: string | null;
  status: string;
  notes: string | null;
  createdAt: string;
  activities: DevelopmentActivity[];
}

export interface CompetencyGap {
  competencyId: string;
  competencyName: string;
  isMandatory: boolean;
  employeeStatus: string;
  requiredLevel: string;
  achievedLevel: string | null;
  isGap: boolean;
}

export interface CareerDevelopmentGapAnalysis {
  employeeId: string;
  targetPositionId: string;
  competencies: CompetencyGap[];
}

export interface GapRecommendations {
  summary: string;
}

export interface CreateCareerDevelopmentPlanRequest {
  employeeId: string;
  careerGoal: string;
  targetPositionId: string | null;
  notes: string | null;
}

export interface UpdateCareerDevelopmentPlanRequest {
  careerGoal: string;
  targetPositionId: string | null;
  notes: string | null;
}
