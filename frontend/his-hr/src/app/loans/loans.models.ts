/** `name` must match the GreenLand.Domain.Entities.Hr.LoanType enum member exactly -- the API returns LoanType.ToString().
 * `translationKey` maps to `loans.types.*` in the i18n catalogs. */
export const LOAN_TYPES = [
  { value: 0, name: 'EmployeeLoan', translationKey: 'employeeLoan' },
  { value: 1, name: 'SalaryAdvance', translationKey: 'salaryAdvance' },
  { value: 2, name: 'EmergencyAdvance', translationKey: 'emergencyAdvance' },
] as const;

export const CANCELLABLE_LOAN_STATUSES = ['PendingApproval', 'Approved'];

/** `name` must match the GreenLand.Domain.Entities.Hr.LoanStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `loans.statuses.*` in the i18n catalogs. */
export const LOAN_STATUSES = [
  { name: 'PendingApproval', translationKey: 'pendingApproval' },
  { name: 'Approved', translationKey: 'approved' },
  { name: 'Active', translationKey: 'active' },
  { name: 'Completed', translationKey: 'completed' },
  { name: 'Rejected', translationKey: 'rejected' },
  { name: 'Cancelled', translationKey: 'cancelled' },
] as const;

export interface EmployeeLoan {
  id: string;
  employeeId: string;
  employeeName: string;
  loanType: string;
  principal: number;
  interestRate: number | null;
  numberOfInstallments: number;
  totalRepayable: number;
  monthlyInstallment: number;
  startDate: string;
  balance: number;
  status: string;
  reason: string | null;
  approvedBy: string | null;
  approvedAt: string | null;
  disbursedAt: string | null;
  rejectionReason: string | null;
  cancellationReason: string | null;
  createdAt: string;
}

export interface CreateEmployeeLoanRequest {
  employeeId: string;
  loanType: number;
  principal: number;
  interestRate: number | null;
  numberOfInstallments: number;
  startDate: string;
  reason: string | null;
}
