/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollComponentType enum member exactly -- the API returns ComponentType.ToString().
 * `translationKey` maps to `payrollComponents.types.*` in the i18n catalogs. */
export const PAYROLL_COMPONENT_TYPES = [
  { value: 1, name: 'Earning', translationKey: 'earning' },
  { value: 2, name: 'Deduction', translationKey: 'deduction' },
  { value: 3, name: 'EmployerContribution', translationKey: 'employerContribution' },
] as const;

/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollCalculationMethod enum member exactly -- the API returns CalculationMethod.ToString().
 * `translationKey` maps to `payrollComponents.calculationMethods.*` in the i18n catalogs. */
export const PAYROLL_CALCULATION_METHODS = [
  { value: 1, name: 'FixedAmount', translationKey: 'fixedAmount' },
  { value: 2, name: 'PercentageOfBasicSalary', translationKey: 'percentageOfBasicSalary' },
  { value: 3, name: 'PercentageOfGrossEarnings', translationKey: 'percentageOfGrossEarnings' },
  { value: 4, name: 'OvertimeHoursRate', translationKey: 'overtimeHoursRate' },
  { value: 5, name: 'LateMinutesRate', translationKey: 'lateMinutesRate' },
  { value: 6, name: 'UnpaidLeaveDaysRate', translationKey: 'unpaidLeaveDaysRate' },
  { value: 7, name: 'NightMinutesRate', translationKey: 'nightMinutesRate' },
  { value: 8, name: 'WeekendMinutesRate', translationKey: 'weekendMinutesRate' },
  { value: 9, name: 'HolidayMinutesRate', translationKey: 'holidayMinutesRate' },
  { value: 10, name: 'SourceEventAmount', translationKey: 'sourceEventAmount' },
] as const;

export const PAYROLL_SOURCE_EVENT_AMOUNT_METHOD = 10;

/** `name` must match the GreenLand.Domain.Entities.Hr.PayrollSourceEventType enum member exactly -- the API returns SourceEventType.ToString().
 * `translationKey` maps to `payrollComponents.sourceEventTypes.*` in the i18n catalogs. */
export const PAYROLL_SOURCE_EVENT_TYPES = [
  { value: 1, name: 'CallBackCompensation', translationKey: 'callBackCompensation' },
  { value: 2, name: 'OnCallAllowance', translationKey: 'onCallAllowance' },
  { value: 3, name: 'LeaveEncashment', translationKey: 'leaveEncashment' },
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
