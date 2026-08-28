/** `name` must match the GreenLand.Domain.Entities.Hr.PipOutcome enum member exactly -- the API returns
 * Outcome.ToString(). Doubles as the plan's status: InProgress/Extended are the open states, Successful/Unsuccessful
 * are the closed outcomes. `translationKey` maps to `performanceImprovementPlans.outcomes.*` in the i18n catalogs. */
export const PIP_OUTCOMES = [
  { name: 'InProgress', translationKey: 'inProgress' },
  { name: 'Successful', translationKey: 'successful' },
  { name: 'Unsuccessful', translationKey: 'unsuccessful' },
  { name: 'Extended', translationKey: 'extended' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PipObjectiveStatus enum member exactly -- the API returns
 * Status.ToString(). `translationKey` maps to `performanceImprovementPlans.objectiveStatuses.*` in the i18n catalogs. */
export const PIP_OBJECTIVE_STATUSES = [
  { name: 'Open', translationKey: 'open' },
  { name: 'Completed', translationKey: 'completed' },
] as const;

export interface PipObjective {
  id: string;
  planId: string;
  description: string;
  targetDate: string;
  status: string;
  completedAt: string | null;
}

export interface PerformanceImprovementPlan {
  id: string;
  employeeId: string;
  employeeName: string;
  managerId: string;
  managerName: string;
  hrRepresentativeId: string | null;
  hrRepresentativeName: string | null;
  issue: string;
  expectedImprovement: string;
  supportProvided: string | null;
  startDate: string;
  endDate: string;
  outcome: string;
  closedAt: string | null;
  closureNotes: string | null;
  createdAt: string;
  objectives: PipObjective[];
}

export interface CreatePerformanceImprovementPlanRequest {
  employeeId: string;
  managerId: string;
  issue: string;
  expectedImprovement: string;
  supportProvided: string | null;
  startDate: string;
  endDate: string;
  hrRepresentativeId: string | null;
}
