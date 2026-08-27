export interface ReportColumn {
  key: string;
  label: string;
}

export interface ReportResultDto {
  columns: ReportColumn[];
  rows: Record<string, string | number | boolean | null>[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
}

/** `value` must match GreenLand.Application.Features.Hr.Reports.EmployeeReportType exactly (sent as an integer). */
export const EMPLOYEE_REPORT_TYPES = [
  { value: 1, label: 'Master' },
  { value: 2, label: 'New Hires' },
  { value: 3, label: 'Terminations' },
  { value: 4, label: 'Status' },
  { value: 5, label: 'Age Distribution' },
  { value: 6, label: 'Service Duration' },
  { value: 7, label: 'Employment Types' },
  { value: 8, label: 'Department Distribution' },
  { value: 9, label: 'Grade Distribution' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.WorkforceReportType exactly (sent as an integer). */
export const WORKFORCE_REPORT_TYPES = [
  { value: 1, label: 'Headcount' },
  { value: 2, label: 'FTE' },
  { value: 3, label: 'Vacancies' },
  { value: 4, label: 'Turnover' },
  { value: 5, label: 'Retention' },
  { value: 6, label: 'Absenteeism' },
  { value: 7, label: 'Workforce Demand' },
  { value: 8, label: 'Skill Gaps' },
  { value: 9, label: 'Workforce Cost' },
  { value: 10, label: 'Labor Cost Per Department' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.CredentialingReportType exactly (sent as an integer). */
export const CREDENTIALING_REPORT_TYPES = [
  { value: 1, label: 'Expiring Credentials' },
  { value: 2, label: 'Expired Licenses' },
  { value: 3, label: 'Missing Credentials' },
  { value: 4, label: 'Verification Status' },
  { value: 5, label: 'Privilege Status' },
  { value: 6, label: 'Credential Compliance' },
  { value: 7, label: 'FPPE' },
  { value: 8, label: 'OPPE' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.AttendanceReportType exactly (sent as an integer). */
export const ATTENDANCE_REPORT_TYPES = [
  { value: 1, label: 'Daily Attendance' },
  { value: 2, label: 'Late Employees' },
  { value: 3, label: 'Early Leave' },
  { value: 4, label: 'Absence' },
  { value: 5, label: 'Missing Punch' },
  { value: 6, label: 'Overtime' },
  { value: 7, label: 'Attendance Adjustments' },
  { value: 8, label: 'Department Attendance' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.RosterReportType exactly (sent as an integer). */
export const ROSTER_REPORT_TYPES = [
  { value: 1, label: 'Staff Coverage' },
  { value: 2, label: 'Skill Mix' },
  { value: 3, label: 'Understaffing' },
  { value: 4, label: 'Overstaffing' },
  { value: 5, label: 'Open Shifts' },
  { value: 6, label: 'Shift Swaps' },
  { value: 7, label: 'Overtime Risk' },
  { value: 8, label: 'Rest Rule Violations' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.LeaveReportType exactly (sent as an integer). */
export const LEAVE_REPORT_TYPES = [
  { value: 1, label: 'Leave Balance' },
  { value: 2, label: 'Leave Utilization' },
  { value: 3, label: 'Leave Liability' },
  { value: 4, label: 'Absence' },
  { value: 5, label: 'Carry Forward' },
  { value: 6, label: 'Expiring Leave' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.PayrollReportType exactly (sent as an integer). */
export const PAYROLL_REPORT_TYPES = [
  { value: 1, label: 'Payroll Register' },
  { value: 2, label: 'Payroll Summary' },
  { value: 3, label: 'Payroll Variance' },
  { value: 4, label: 'Salary Components' },
  { value: 5, label: 'Allowances' },
  { value: 6, label: 'Deductions' },
  { value: 7, label: 'Overtime' },
  { value: 8, label: 'Bank Payment' },
  { value: 9, label: 'Tax' },
  { value: 10, label: 'Social Security' },
  { value: 11, label: 'Employer Contributions' },
  { value: 12, label: 'Cost Center Payroll' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.PerformanceReportType exactly (sent as an integer). */
export const PERFORMANCE_REPORT_TYPES = [
  { value: 1, label: 'Rating Distribution' },
  { value: 2, label: 'Goal Achievement' },
  { value: 3, label: 'Department Performance' },
  { value: 4, label: 'Calibration' },
  { value: 5, label: 'High Performers' },
  { value: 6, label: 'Low Performers' },
  { value: 7, label: 'PIP' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.TrainingReportType exactly (sent as an integer). */
export const TRAINING_REPORT_TYPES = [
  { value: 1, label: 'Mandatory Training Compliance' },
  { value: 2, label: 'Course Completion' },
  { value: 3, label: 'Expiring Training' },
  { value: 4, label: 'Missing Training' },
  { value: 5, label: 'Training Cost' },
  { value: 6, label: 'Employee Training History' },
] as const;
