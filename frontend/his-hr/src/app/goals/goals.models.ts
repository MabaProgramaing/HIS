/** `name` must match the GreenLand.Domain.Entities.Hr.GoalLevel enum member exactly. */
export const GOAL_LEVELS = [
  { value: 0, name: 'Corporate', label: 'Corporate' },
  { value: 1, name: 'Department', label: 'Department' },
  { value: 2, name: 'Team', label: 'Team' },
  { value: 3, name: 'Individual', label: 'Individual' },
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
