/** `name` must match the GreenLand.Domain.Entities.Hr.TerminationReason enum member exactly -- the API sends/receives it as an integer (no string converter is configured). */
export const TERMINATION_REASONS = [
  { value: 1, name: 'Resignation', label: 'Resignation' },
  { value: 2, name: 'Retirement', label: 'Retirement' },
  { value: 3, name: 'ContractExpiration', label: 'Contract Expiration' },
  { value: 4, name: 'EmployerTermination', label: 'Employer Termination' },
  { value: 5, name: 'Death', label: 'Death' },
  { value: 6, name: 'EndOfTraining', label: 'End of Training' },
  { value: 7, name: 'EndOfSecondment', label: 'End of Secondment' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.OffboardingCaseStatus enum member exactly -- the API sends/receives it as an integer (no string converter is configured). */
export const OFFBOARDING_CASE_STATUSES = [
  { value: 1, name: 'Initiated', label: 'Initiated' },
  { value: 2, name: 'ManagerAcknowledged', label: 'Manager Acknowledged' },
  { value: 3, name: 'HrReviewed', label: 'HR Reviewed' },
  { value: 4, name: 'ClearanceInProgress', label: 'Clearance In Progress' },
  { value: 5, name: 'ClearanceComplete', label: 'Clearance Complete' },
  { value: 6, name: 'FinalSettlementApproved', label: 'Final Settlement Approved' },
  { value: 7, name: 'Closed', label: 'Closed' },
] as const;

/** Display labels for the `area` string the API returns (GreenLand.Domain.Entities.Hr.OffboardingClearanceArea, always serialized to its member name for this DTO). */
export const CLEARANCE_AREA_LABELS: Record<string, string> = {
  AssetReturn: 'Asset Return',
  AccessRevocation: 'Access Revocation',
  FinanceClearance: 'Finance Clearance',
  DepartmentClearance: 'Department Clearance',
  LoanSettlement: 'Loan Settlement',
  LeaveSettlement: 'Leave Settlement',
  PharmacyClearance: 'Pharmacy Clearance',
  LaboratoryClearance: 'Laboratory Clearance',
  LibraryClearance: 'Library Clearance',
};

export interface OffboardingCase {
  id: string;
  employeeId: string;
  employeeName: string;
  employeeNumber: string;
  terminationReason: string;
  noticeDate: string;
  lastWorkingDate: string;
  initiatedBy: string;
  status: string;
  exitInterviewCompleted: boolean;
  exitInterviewNotes: string | null;
  knowledgeTransferCompleted: boolean;
  knowledgeTransferNotes: string | null;
  experienceCertificateIssued: boolean;
  finalSettlementPayrollRunId: string | null;
  rehireEligible: boolean | null;
  rehireNotes: string | null;
  closureNotes: string | null;
  closedAt: string | null;
  createdAt: string;
}

export interface OffboardingClearance {
  id: string;
  offboardingCaseId: string;
  area: string;
  status: string;
  notes: string | null;
  completedBy: string | null;
  completedAt: string | null;
}

export interface CreateOffboardingCaseRequest {
  employeeId: string;
  terminationReason: number;
  noticeDate: string;
  lastWorkingDate: string;
  initiatedBy: string;
}

export interface CloseOffboardingCaseRequest {
  rehireEligible: boolean;
  rehireNotes: string | null;
  closureNotes: string | null;
}

export interface LeaveEncashmentLine {
  leaveTypeId: string;
  leaveTypeName: string;
  days: number;
  amount: number;
}

/** Matches FinalSettlementResultDto -- returned by both the read-only preview and the command that actually creates the PayrollRun. */
export interface FinalSettlementResult {
  employeeId: string;
  lastWorkingDate: string;
  baseSalary: number;
  dailyRate: number;
  calendarDaysInRatePeriod: number;
  paidThroughDate: string;
  outstandingSalary: number;
  leaveEncashment: number;
  leaveEncashmentLines: LeaveEncashmentLine[];
  overtime: number;
  bonuses: number;
  allowances: number;
  completedYearsOfService: number;
  endOfServiceBenefit: number;
  endOfServiceFormulaNote: string;
  loans: number;
  deductions: number;
  assetLiabilities: number | null;
  assetLiabilitiesNote: string;
  finalNetPayment: number;
}
