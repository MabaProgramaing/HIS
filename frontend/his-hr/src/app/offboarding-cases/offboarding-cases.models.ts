/** `name` must match the GreenLand.Domain.Entities.Hr.TerminationReason enum member exactly -- the API sends/receives it as an integer (no string converter is configured).
 * `translationKey` maps to `offboardingCases.reasons.*` in the i18n catalogs. */
export const TERMINATION_REASONS = [
  { value: 1, name: 'Resignation', translationKey: 'resignation' },
  { value: 2, name: 'Retirement', translationKey: 'retirement' },
  { value: 3, name: 'ContractExpiration', translationKey: 'contractExpiration' },
  { value: 4, name: 'EmployerTermination', translationKey: 'employerTermination' },
  { value: 5, name: 'Death', translationKey: 'death' },
  { value: 6, name: 'EndOfTraining', translationKey: 'endOfTraining' },
  { value: 7, name: 'EndOfSecondment', translationKey: 'endOfSecondment' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.OffboardingCaseStatus enum member exactly -- the API sends/receives it as an integer (no string converter is configured).
 * `translationKey` maps to `offboardingCases.statuses.*` in the i18n catalogs. */
export const OFFBOARDING_CASE_STATUSES = [
  { value: 1, name: 'Initiated', translationKey: 'initiated' },
  { value: 2, name: 'ManagerAcknowledged', translationKey: 'managerAcknowledged' },
  { value: 3, name: 'HrReviewed', translationKey: 'hrReviewed' },
  { value: 4, name: 'ClearanceInProgress', translationKey: 'clearanceInProgress' },
  { value: 5, name: 'ClearanceComplete', translationKey: 'clearanceComplete' },
  { value: 6, name: 'FinalSettlementApproved', translationKey: 'finalSettlementApproved' },
  { value: 7, name: 'Closed', translationKey: 'closed' },
] as const;

/** `name` matches the GreenLand.Domain.Entities.Hr.OffboardingClearanceStatus enum member exactly -- the API always serializes clearance `status` to its member name (string), never the integer.
 * `translationKey` maps to `offboardingCases.clearanceStatuses.*` in the i18n catalogs. */
export const OFFBOARDING_CLEARANCE_STATUSES = [
  { name: 'Pending', translationKey: 'pending' },
  { name: 'Complete', translationKey: 'complete' },
  { name: 'Waived', translationKey: 'waived' },
] as const;

/** `name` matches the `area` string the API returns (GreenLand.Domain.Entities.Hr.OffboardingClearanceArea, always serialized to its member name for this DTO).
 * `translationKey` maps to `offboardingCases.clearanceAreas.*` in the i18n catalogs. */
export const CLEARANCE_AREAS = [
  { name: 'AssetReturn', translationKey: 'assetReturn' },
  { name: 'AccessRevocation', translationKey: 'accessRevocation' },
  { name: 'FinanceClearance', translationKey: 'financeClearance' },
  { name: 'DepartmentClearance', translationKey: 'departmentClearance' },
  { name: 'LoanSettlement', translationKey: 'loanSettlement' },
  { name: 'LeaveSettlement', translationKey: 'leaveSettlement' },
  { name: 'PharmacyClearance', translationKey: 'pharmacyClearance' },
  { name: 'LaboratoryClearance', translationKey: 'laboratoryClearance' },
  { name: 'LibraryClearance', translationKey: 'libraryClearance' },
] as const;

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
