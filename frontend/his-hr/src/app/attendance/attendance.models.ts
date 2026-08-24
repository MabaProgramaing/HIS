/** `value` must match GreenLand.Domain.Entities.Hr.PunchType. */
export const PUNCH_TYPES = [
  { value: 1, label: 'Check In' },
  { value: 2, label: 'Check Out' },
  { value: 3, label: 'Break Start' },
  { value: 4, label: 'Break End' },
] as const;

/** Only the device-free sources are offered here -- device-sourced punches are ingested by a device adapter, not entered by hand. */
export const MANUAL_ATTENDANCE_SOURCES = [
  { value: 8, label: 'Manual' },
  { value: 7, label: 'Web' },
  { value: 6, label: 'Mobile' },
] as const;

export interface AttendanceRecord {
  id: string;
  employeeId: string;
  employeeName: string;
  attendanceDate: string;
  shiftId: string | null;
  shiftName: string | null;
  checkInAt: string | null;
  checkOutAt: string | null;
  workingMinutes: number;
  requiredMinutes: number;
  lateMinutes: number;
  earlyLeaveMinutes: number;
  overtimeMinutes: number;
  nightMinutes: number;
  weekendMinutes: number;
  holidayMinutes: number;
  breakMinutes: number;
  hasMissingPunch: boolean;
  isAbsent: boolean;
  isHoliday: boolean;
  isWeekend: boolean;
  lastCalculatedAt: string;
}

export interface RawAttendanceTransaction {
  id: string;
  deviceId: string | null;
  deviceName: string | null;
  employeeId: string;
  employeeName: string;
  punchTimestamp: string;
  punchType: string;
  source: string;
  location: string | null;
  importBatchId: string | null;
  receivedAt: string;
}
