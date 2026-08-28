/** `name` must match the GreenLand.Domain.Entities.Hr.BenefitPlanType enum member exactly -- the API returns PlanType.ToString().
 * `translationKey` maps to `benefits.planTypes.*` in the i18n catalogs. */
export const BENEFIT_PLAN_TYPES = [
  { value: 0, name: 'Transportation', translationKey: 'transportation' },
  { value: 1, name: 'Housing', translationKey: 'housing' },
  { value: 2, name: 'Meals', translationKey: 'meals' },
  { value: 3, name: 'Mobile', translationKey: 'mobile' },
  { value: 4, name: 'Education', translationKey: 'education' },
  { value: 5, name: 'EmployeeDiscount', translationKey: 'employeeDiscount' },
  { value: 6, name: 'Wellness', translationKey: 'wellness' },
  { value: 7, name: 'Retirement', translationKey: 'retirement' },
  { value: 8, name: 'Pension', translationKey: 'pension' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.BenefitEnrollmentStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `benefits.enrollmentStatuses.*` in the i18n catalogs. */
export const BENEFIT_ENROLLMENT_STATUSES = [
  { name: 'Active', translationKey: 'active' },
  { name: 'Terminated', translationKey: 'terminated' },
  { name: 'Cancelled', translationKey: 'cancelled' },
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
