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
