/** `value`/`name` must match GreenLand.Domain.Entities.Hr.AccrualFrequency exactly -- the API returns AccrualFrequency.ToString().
 * `translationKey` maps to `leaveConfig.policies.accrualFrequencyTypes.*` in the i18n catalogs. */
export const ACCRUAL_FREQUENCIES = [
  { value: 1, name: 'Monthly', translationKey: 'monthly' },
  { value: 2, name: 'Annual', translationKey: 'annual' },
  { value: 3, name: 'Upfront', translationKey: 'upfront' },
] as const;

export interface LeaveType {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  isPaid: boolean;
  isActive: boolean;
  isUsedForLateArrivalDeduction: boolean;
}

export interface CreateLeaveTypeRequest {
  code: string;
  name: string;
  isPaid: boolean;
  arabicName: string | null;
  isUsedForLateArrivalDeduction: boolean;
}

export interface UpdateLeaveTypeRequest {
  id: string;
  name: string;
  isPaid: boolean;
  arabicName: string | null;
  isUsedForLateArrivalDeduction: boolean;
}

export interface LeavePolicy {
  id: string;
  leaveTypeId: string;
  leaveTypeName: string;
  effectiveFrom: string;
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
  effectiveFrom: string;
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
