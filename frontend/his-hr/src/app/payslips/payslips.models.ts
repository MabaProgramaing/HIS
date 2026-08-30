/** `name` must match the GreenLand.Domain.Entities.Hr.PayslipStatus enum member exactly -- the API returns Status.ToString().
 * `translationKey` maps to `payslips.statuses.*` in the i18n catalogs. */
export const PAYSLIP_STATUSES = [
  { value: 1, name: 'Calculated', translationKey: 'calculated' },
  { value: 2, name: 'Locked', translationKey: 'locked' },
  { value: 3, name: 'Voided', translationKey: 'voided' },
  { value: 4, name: 'Reversed', translationKey: 'reversed' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollComponentType enum member exactly -- the API returns Type.ToString().
 * `translationKey` maps to `payslips.lineItems.componentTypes.*` in the i18n catalogs. */
export const PAYSLIP_LINE_COMPONENT_TYPES = [
  { value: 1, name: 'Earning', translationKey: 'earning' },
  { value: 2, name: 'Deduction', translationKey: 'deduction' },
  { value: 3, name: 'EmployerContribution', translationKey: 'employerContribution' },
] as const;

export interface Payslip {
  id: string;
  payrollRunId: string;
  employeeId: string;
  employeeName: string;
  positionId: string;
  baseSalarySnapshot: number;
  currency: string | null;
  grossEarnings: number;
  totalDeductions: number;
  totalEmployerContributions: number;
  netPay: number;
  ytdGrossEarnings: number;
  ytdTotalDeductions: number;
  ytdNetPay: number;
  status: string;
  voidReason: string | null;
  reverseReason: string | null;
}

export interface PayslipLine {
  id: string;
  payslipId: string;
  payrollComponentId: string | null;
  componentCodeSnapshot: string;
  componentNameSnapshot: string;
  componentType: string;
  amount: number;
}

export interface AddManualPayslipLineRequest {
  payrollComponentId: string;
  amount: number;
  leaveTypeId: string | null;
  encashedDays: number | null;
}
