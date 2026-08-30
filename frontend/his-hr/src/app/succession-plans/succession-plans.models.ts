/** `name` must match the GreenLand.Domain.Entities.Hr.RiskLevel enum member exactly.
 * `translationKey` maps to `successionPlans.riskLevels.*` in the i18n catalogs. */
export const RISK_LEVELS = [
  { value: 0, name: 'Low', label: 'Low', translationKey: 'low' },
  { value: 1, name: 'Medium', label: 'Medium', translationKey: 'medium' },
  { value: 2, name: 'High', label: 'High', translationKey: 'high' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.SuccessionReadinessLevel enum member exactly.
 * `translationKey` maps to `successionPlans.readinessLevels.*` in the i18n catalogs. */
export const READINESS_LEVELS = [
  { value: 0, name: 'ReadyNow', label: 'Ready Now', translationKey: 'readyNow' },
  { value: 1, name: 'ReadyIn6Months', label: 'Ready in 6 Months', translationKey: 'readyIn6Months' },
  { value: 2, name: 'ReadyIn1Year', label: 'Ready in 1 Year', translationKey: 'readyIn1Year' },
  { value: 3, name: 'ReadyIn2Years', label: 'Ready in 2 Years', translationKey: 'readyIn2Years' },
  { value: 4, name: 'DevelopmentRequired', label: 'Development Required', translationKey: 'developmentRequired' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PotentialRating enum member exactly.
 * `translationKey` maps to `successionPlans.potentialRatings.*` in the i18n catalogs. */
export const POTENTIAL_RATINGS = [
  { value: 0, name: 'Low', label: 'Low', translationKey: 'low' },
  { value: 1, name: 'Medium', label: 'Medium', translationKey: 'medium' },
  { value: 2, name: 'High', label: 'High', translationKey: 'high' },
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
