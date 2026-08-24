/** `value` must match GreenLand.Domain.Entities.Hr.PayrollComponentType. */
export const PAYROLL_COMPONENT_TYPES = [
  { value: 1, label: 'Earning' },
  { value: 2, label: 'Deduction' },
  { value: 3, label: 'Employer Contribution' },
] as const;

/** `value` must match GreenLand.Domain.Entities.Hr.PayrollCalculationMethod. */
export const PAYROLL_CALCULATION_METHODS = [
  { value: 1, label: 'Fixed Amount' },
  { value: 2, label: 'Percentage of Basic Salary' },
  { value: 3, label: 'Percentage of Gross Earnings' },
  { value: 4, label: 'Overtime Hours Rate' },
  { value: 5, label: 'Late Minutes Rate' },
  { value: 6, label: 'Unpaid Leave Days Rate' },
  { value: 7, label: 'Night Minutes Rate' },
  { value: 8, label: 'Weekend Minutes Rate' },
  { value: 9, label: 'Holiday Minutes Rate' },
  { value: 10, label: 'Source Event Amount' },
] as const;

export const PAYROLL_SOURCE_EVENT_AMOUNT_METHOD = 10;

/** `value` must match GreenLand.Domain.Entities.Hr.PayrollSourceEventType. */
export const PAYROLL_SOURCE_EVENT_TYPES = [
  { value: 1, label: 'Call-Back Compensation' },
  { value: 2, label: 'On-Call Allowance' },
  { value: 3, label: 'Leave Encashment' },
] as const;

export interface PayrollComponent {
  id: string;
  code: string;
  name: string;
  arabicName: string | null;
  componentType: string;
  calculationMethod: string;
  sourceEventType: string | null;
  rateValue: number | null;
  calculationOrder: number;
  requiresManualAmountPerRun: boolean;
  facilityId: string | null;
  facilityName: string | null;
  employeeType: string | null;
  minJobGradeLevel: number | null;
  isActive: boolean;
}

export interface CreatePayrollComponentRequest {
  code: string;
  name: string;
  arabicName: string | null;
  componentType: number;
  calculationMethod: number;
  sourceEventType: number | null;
  rateValue: number | null;
  calculationOrder: number;
  requiresManualAmountPerRun: boolean;
  facilityId: string | null;
  employeeType: number | null;
  minJobGradeLevel: number | null;
}
