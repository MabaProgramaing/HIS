/** `name` must match the GreenLand.Domain.Entities.Hr.GoalLevel enum member exactly.
 * `translationKey` maps to `goals.levels.*` in the i18n catalogs. */
export const GOAL_LEVELS = [
  { value: 0, name: 'Corporate', translationKey: 'corporate' },
  { value: 1, name: 'Department', translationKey: 'department' },
  { value: 2, name: 'Team', translationKey: 'team' },
  { value: 3, name: 'Individual', translationKey: 'individual' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PerformanceGoalStatus enum member exactly.
 * `translationKey` maps to `goals.statuses.*` in the i18n catalogs. */
export const GOAL_STATUSES = [
  { name: 'Draft', translationKey: 'draft' },
  { name: 'Active', translationKey: 'active' },
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

export interface PerformanceGoal {
  id: string;
  employeeId: string;
  employeeName: string;
  cycleId: string;
  level: string;
  description: string;
  measurement: string;
  target: string;
  baseline: string | null;
  weight: number;
  dueDate: string;
  status: string;
  progressPercent: number;
  latestEvidence: string | null;
  managerRating: number | null;
  employeeRating: number | null;
  createdAt: string;
}

export interface GoalProgressUpdate {
  id: string;
  goalId: string;
  progressPercent: number;
  evidence: string | null;
  updatedById: string;
  updatedByName: string;
  recordedAt: string;
}

export interface CreateGoalRequest {
  employeeId: string;
  cycleId: string;
  level: number;
  description: string;
  measurement: string;
  target: string;
  baseline: string | null;
  weight: number;
  dueDate: string;
}

export interface RecordGoalProgressRequest {
  progressPercent: number;
  evidence: string | null;
  updatedById: string;
}
