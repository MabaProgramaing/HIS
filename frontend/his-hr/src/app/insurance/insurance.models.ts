/** `name` must match the GreenLand.Domain.Entities.Hr.InsuranceCoverageType enum member exactly -- the API returns CoverageType.ToString().
 * `translationKey` maps to `insurance.coverageTypes.*` in the i18n catalogs. */
export const INSURANCE_COVERAGE_TYPES = [
  { value: 0, name: 'Medical', translationKey: 'medical' },
  { value: 1, name: 'Life', translationKey: 'life' },
  { value: 2, name: 'Family', translationKey: 'family' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.InsuranceEnrollmentStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `insurance.enrollmentStatuses.*` in the i18n catalogs. */
export const INSURANCE_ENROLLMENT_STATUSES = [
  { name: 'PendingApproval', translationKey: 'pendingApproval' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Terminated', translationKey: 'terminated' },
] as const;

export interface InsuranceProvider {
  id: string;
  code: string;
  name: string;
  contactInfo: string | null;
  isActive: boolean;
}

export interface InsurancePlan {
  id: string;
  insuranceProviderId: string;
  providerName: string;
  code: string;
  name: string;
  coverageType: string;
  defaultEmployeeContribution: number;
  defaultEmployerContribution: number;
  coverageDetails: string | null;
  isActive: boolean;
}

export interface InsuranceEnrollment {
  id: string;
  employeeId: string;
  employeeName: string;
  insurancePlanId: string;
  planName: string;
  providerName: string;
  coverageType: string;
  startDate: string;
  endDate: string | null;
  employeeContribution: number;
  employerContribution: number;
  cardNumber: string | null;
  status: string;
  approvedBy: string | null;
  approvedAt: string | null;
  rejectionReason: string | null;
  terminationReason: string | null;
  dependentNames: string[];
  createdAt: string;
}

export interface CreateInsuranceProviderRequest {
  code: string;
  name: string;
  contactInfo: string | null;
}

export interface UpdateInsuranceProviderRequest {
  name: string;
  contactInfo: string | null;
}

export interface CreateInsurancePlanRequest {
  insuranceProviderId: string;
  code: string;
  name: string;
  coverageType: number;
  defaultEmployeeContribution: number;
  defaultEmployerContribution: number;
  coverageDetails: string | null;
}

export interface UpdateInsurancePlanRequest {
  name: string;
  defaultEmployeeContribution: number;
  defaultEmployerContribution: number;
  coverageDetails: string | null;
}

export interface CreateInsuranceEnrollmentRequest {
  employeeId: string;
  insurancePlanId: string;
  startDate: string;
  employeeContribution: number;
  employerContribution: number;
  dependentIds: string[] | null;
}
