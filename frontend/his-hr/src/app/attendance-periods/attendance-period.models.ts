export const ATTENDANCE_PERIOD_STATUSES = ['Open', 'Review', 'Closed', 'Exported'];

export interface AttendancePeriod {
  id: string;
  facilityId: string;
  facilityName: string;
  periodStart: string;
  periodEnd: string;
  status: string;
  reviewStartedAt: string | null;
  closedAt: string | null;
  exportedAt: string | null;
}

export interface AttendancePeriodException {
  employeeId: string;
  employeeNumber: string;
  employeeName: string;
  attendanceDate: string;
  hasMissingPunch: boolean;
  isAbsent: boolean;
}

export interface CloseAttendancePeriodResult {
  id: string;
  unresolvedExceptionCount: number;
}
