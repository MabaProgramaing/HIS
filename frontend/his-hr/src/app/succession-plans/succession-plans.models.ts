/** `name` must match the GreenLand.Domain.Entities.Hr.RiskLevel enum member exactly. */
export const RISK_LEVELS = [
  { value: 0, name: 'Low', label: 'Low' },
  { value: 1, name: 'Medium', label: 'Medium' },
  { value: 2, name: 'High', label: 'High' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.SuccessionReadinessLevel enum member exactly. */
export const READINESS_LEVELS = [
  { value: 0, name: 'ReadyNow', label: 'Ready Now' },
  { value: 1, name: 'ReadyIn6Months', label: 'Ready in 6 Months' },
  { value: 2, name: 'ReadyIn1Year', label: 'Ready in 1 Year' },
  { value: 3, name: 'ReadyIn2Years', label: 'Ready in 2 Years' },
  { value: 4, name: 'DevelopmentRequired', label: 'Development Required' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PotentialRating enum member exactly. */
export const POTENTIAL_RATINGS = [
  { value: 0, name: 'Low', label: 'Low' },
  { value: 1, name: 'Medium', label: 'Medium' },
  { value: 2, name: 'High', label: 'High' },
] as const;

export interface SuccessionCandidate {
  id: string;
  planId: string;
  positionId: string;
  positionCode: string;
  employeeId: string;
  employeeName: string;
  readinessLevel: string;
  potentialRating: string;
  retentionRisk: string;
  developmentNeeds: string | null;
  createdAt: string;
}

export interface SuccessionPlan {
  id: string;
  positionId: string;
  positionCode: string;
  currentHolderEmployeeId: string | null;
  currentHolderName: string | null;
  riskOfVacancy: string;
  notes: string | null;
  isActive: boolean;
  createdAt: string;
  candidates: SuccessionCandidate[];
}

export interface CreateSuccessionPlanRequest {
  positionId: string;
  currentHolderEmployeeId: string | null;
  riskOfVacancy: number;
  notes: string | null;
}

export interface AddSuccessionCandidateRequest {
  employeeId: string;
  readinessLevel: number;
  potentialRating: number;
  retentionRisk: number;
  developmentNeeds: string | null;
}

export interface UpdateSuccessionCandidateAssessmentRequest {
  readinessLevel: number;
  potentialRating: number;
  retentionRisk: number;
  developmentNeeds: string | null;
}
