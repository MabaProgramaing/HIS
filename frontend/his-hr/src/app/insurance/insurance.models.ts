export const INSURANCE_COVERAGE_TYPES = [
  { value: 0, label: 'Medical' },
  { value: 1, label: 'Life' },
  { value: 2, label: 'Family' },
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
