/** `label` values are for display when untranslated; `value` must match the GreenLand.Domain.Entities.Hr.ShiftType enum
 * member order (1-based). `translationKey` maps to `shifts.types.*` in the i18n catalogs. */
export const SHIFT_TYPES = [
  { value: 1, label: 'Morning', translationKey: 'morning' },
  { value: 2, label: 'Evening', translationKey: 'evening' },
  { value: 3, label: 'Night', translationKey: 'night' },
  { value: 4, label: '8-Hour', translationKey: 'eightHour' },
  { value: 5, label: '10-Hour', translationKey: 'tenHour' },
  { value: 6, label: '12-Hour', translationKey: 'twelveHour' },
  { value: 7, label: '24-Hour Duty', translationKey: 'twentyFourHourDuty' },
  { value: 8, label: 'Flexible', translationKey: 'flexible' },
  { value: 9, label: 'Split', translationKey: 'split' },
  { value: 10, label: 'Custom', translationKey: 'custom' },
] as const;

export interface Shift {
  id: string;
  facilityId: string;
  facilityName: string;
  code: string;
  name: string;
  type: string;
  startTime: string;
  endTime: string;
  crossesMidnight: boolean;
  breakMinutes: number;
  gracePeriodMinutes: number;
  minimumHours: number;
  maximumHours: number;
  nightWindowStart: string | null;
  nightWindowEnd: string | null;
  isActive: boolean;
}

export interface CreateShiftRequest {
  facilityId: string;
  code: string;
  name: string;
  type: number;
  startTime: string;
  endTime: string;
  crossesMidnight: boolean;
  breakMinutes: number;
  gracePeriodMinutes: number;
  minimumHours: number;
  maximumHours: number;
  nightWindowStart: string | null;
  nightWindowEnd: string | null;
}

export interface EmployeeShiftAssignment {
  id: string;
  employeeId: string;
  employeeName: string;
  shiftId: string;
  shiftCode: string;
  shiftName: string;
  effectiveFrom: string;
  effectiveTo: string | null;
}
