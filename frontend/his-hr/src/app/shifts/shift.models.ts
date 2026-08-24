/** `label` values are for display; `value` must match the GreenLand.Domain.Entities.Hr.ShiftType enum member order (1-based). */
export const SHIFT_TYPES = [
  { value: 1, label: 'Morning' },
  { value: 2, label: 'Evening' },
  { value: 3, label: 'Night' },
  { value: 4, label: '8-Hour' },
  { value: 5, label: '10-Hour' },
  { value: 6, label: '12-Hour' },
  { value: 7, label: '24-Hour Duty' },
  { value: 8, label: 'Flexible' },
  { value: 9, label: 'Split' },
  { value: 10, label: 'Custom' },
] as const;

/** `value` matches System.DayOfWeek (Sunday = 0). */
export const WEEKDAYS = [
  { value: 0, label: 'Sunday' },
  { value: 1, label: 'Monday' },
  { value: 2, label: 'Tuesday' },
  { value: 3, label: 'Wednesday' },
  { value: 4, label: 'Thursday' },
  { value: 5, label: 'Friday' },
  { value: 6, label: 'Saturday' },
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
  weekendDay1: string | null;
  weekendDay2: string | null;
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
  weekendDay1: number | null;
  weekendDay2: number | null;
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
