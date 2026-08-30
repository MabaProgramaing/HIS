/** `value` must match GreenLand.Domain.Entities.Hr.PunchType (1-based); `name` matches the raw enum member name the API
 * returns for `RawAttendanceTransaction.punchType` (`PunchType.ToString()`). `translationKey` maps to
 * `attendance.punchTypes.*` in the i18n catalogs. */
export const PUNCH_TYPES = [
  { value: 1, name: 'CheckIn', translationKey: 'checkIn' },
  { value: 2, name: 'CheckOut', translationKey: 'checkOut' },
  { value: 3, name: 'BreakStart', translationKey: 'breakStart' },
  { value: 4, name: 'BreakEnd', translationKey: 'breakEnd' },
] as const;

/** Only the device-free sources are offered here -- device-sourced punches are ingested by a device adapter, not entered
 * by hand. `name`/`translationKey` share the `attendance.sources.*` namespace with `ATTENDANCE_SOURCES` below. */
export const MANUAL_ATTENDANCE_SOURCES = [
  { value: 8, name: 'Manual', translationKey: 'manual' },
  { value: 7, name: 'Web', translationKey: 'web' },
  { value: 6, name: 'Mobile', translationKey: 'mobile' },
] as const;

/** All source values a raw transaction may carry (`MANUAL_ATTENDANCE_SOURCES` above only exposes the ones a person can
 * pick when recording a manual punch) -- `name` matches the raw enum member name the API returns for
 * `RawAttendanceTransaction.source` (`AttendanceSource.ToString()`). `translationKey` maps to `attendance.sources.*`. */
export const ATTENDANCE_SOURCES = [
  { value: 1, name: 'Fingerprint', translationKey: 'fingerprint' },
  { value: 2, name: 'FaceRecognition', translationKey: 'faceRecognition' },
  { value: 3, name: 'Rfid', translationKey: 'rfid' },
  { value: 4, name: 'Nfc', translationKey: 'nfc' },
  { value: 5, name: 'AccessControlTerminal', translationKey: 'accessControlTerminal' },
  { value: 6, name: 'Mobile', translationKey: 'mobile' },
  { value: 7, name: 'Web', translationKey: 'web' },
  { value: 8, name: 'Manual', translationKey: 'manual' },
  { value: 9, name: 'Imported', translationKey: 'imported' },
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

export interface AttendanceRecalculationBacklogItem {
  employeeId: string;
  employeeName: string;
  attendanceDate: string;
  detectedAt: string;
}
