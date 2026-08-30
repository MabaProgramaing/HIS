/** `name` must match the GreenLand.Domain.Entities.Hr.PerformanceReviewCycleStatus enum member exactly -- the API
 * returns Status.ToString(). `translationKey` maps to `performanceReviewCycles.statuses.*` in the i18n catalogs. */
export const PERFORMANCE_REVIEW_CYCLE_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Active', translationKey: 'active' },
  { name: 'Closed', translationKey: 'closed' },
] as const;

export interface PerformanceReviewCycle {
  id: string;
  name: string;
  startDate: string;
  endDate: string;
  status: string;
  goalsWeight: number;
  competenciesWeight: number;
  behaviorWeight: number;
  attendanceWeight: number;
  createdAt: string;
}

export interface CreatePerformanceReviewCycleRequest {
  name: string;
  startDate: string;
  endDate: string;
  goalsWeight: number;
  competenciesWeight: number;
  behaviorWeight: number;
  attendanceWeight: number;
}

export interface UpdateCycleWeightsRequest {
  goalsWeight: number;
  competenciesWeight: number;
  behaviorWeight: number;
  attendanceWeight: number;
}
