export const LOAN_TYPES = [
  { value: 0, label: 'Employee Loan' },
  { value: 1, label: 'Salary Advance' },
  { value: 2, label: 'Emergency Advance' },
] as const;

export const CANCELLABLE_LOAN_STATUSES = ['PendingApproval', 'Approved'];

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
