export const BENEFIT_PLAN_TYPES = [
  { value: 0, label: 'Transportation' },
  { value: 1, label: 'Housing' },
  { value: 2, label: 'Meals' },
  { value: 3, label: 'Mobile' },
  { value: 4, label: 'Education' },
  { value: 5, label: 'Employee Discount' },
  { value: 6, label: 'Wellness' },
  { value: 7, label: 'Retirement' },
  { value: 8, label: 'Pension' },
] as const;

export interface BenefitPlan {
  id: string;
  code: string;
  name: string;
  planType: string;
  employerCost: number;
  employeeCost: number;
  description: string | null;
  allowsDependents: boolean;
  isActive: boolean;
}

export interface BenefitEnrollment {
  id: string;
  employeeId: string;
  employeeName: string;
  benefitPlanId: string;
  benefitPlanName: string;
  dependentId: string | null;
  dependentName: string | null;
  effectiveFrom: string;
  effectiveTo: string | null;
  employerCostOverride: number | null;
  employeeCostOverride: number | null;
  status: string;
  terminationReason: string | null;
  createdAt: string;
}

export interface CreateBenefitPlanRequest {
  code: string;
  name: string;
  planType: number;
  employerCost: number;
  employeeCost: number;
  description: string | null;
  allowsDependents: boolean;
}

export interface UpdateBenefitPlanRequest {
  name: string;
  employerCost: number;
  employeeCost: number;
  description: string | null;
  allowsDependents: boolean;
}

export interface EnrollBenefitRequest {
  employeeId: string;
  benefitPlanId: string;
  dependentId: string | null;
  effectiveFrom: string;
  employerCostOverride: number | null;
  employeeCostOverride: number | null;
}
