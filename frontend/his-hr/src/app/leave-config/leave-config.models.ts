/** `value` must match GreenLand.Domain.Entities.Hr.AccrualFrequency. */
export const ACCRUAL_FREQUENCIES = [
  { value: 1, label: 'Monthly' },
  { value: 2, label: 'Annual' },
  { value: 3, label: 'Upfront' },
] as const;

export interface LeaveType {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isPaid: boolean;
  isActive: boolean;
}

export interface CreateLeaveTypeRequest {
  code: string;
  name: string;
  isPaid: boolean;
  arabicName: string | null;
}

export interface UpdateLeaveTypeRequest {
  id: string;
  name: string;
  isPaid: boolean;
  arabicName: string | null;
}

export interface LeavePolicy {
  id: string;
  leaveTypeId: string;
  leaveTypeName: string;
  facilityId: string | null;
  facilityName: string | null;
  employeeType: string | null;
  gender: string | null;
  minJobGradeLevel: number | null;
  annualEntitlementDays: number;
  accrualFrequency: string;
  accrualAmountPerPeriod: number;
  requiresProbationComplete: boolean;
  minServiceMonths: number | null;
  minRequestDays: number | null;
  maxRequestDays: number | null;
  carryForwardAllowed: boolean;
  carryForwardMaxDays: number | null;
  expiryMonthsAfterYearEnd: number | null;
  requiresAttachmentAboveDays: number | null;
  requiresHrApproval: boolean;
  allowEncashment: boolean;
  maxEncashmentDaysPerYear: number | null;
  allowNegativeBalance: boolean;
  maxNegativeBalanceDays: number | null;
  isActive: boolean;
}

export interface LeavePolicyFormValue {
  leaveTypeId: string | null;
  facilityId: string | null;
  employeeType: number | null;
  gender: number | null;
  minJobGradeLevel: number | null;
  annualEntitlementDays: number;
  accrualFrequency: number;
  accrualAmountPerPeriod: number;
  requiresProbationComplete: boolean;
  minServiceMonths: number | null;
  minRequestDays: number | null;
  maxRequestDays: number | null;
  carryForwardAllowed: boolean;
  carryForwardMaxDays: number | null;
  expiryMonthsAfterYearEnd: number | null;
  requiresAttachmentAboveDays: number | null;
  requiresHrApproval: boolean;
  allowEncashment: boolean;
  maxEncashmentDaysPerYear: number | null;
  allowNegativeBalance: boolean;
  maxNegativeBalanceDays: number | null;
}
