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

/** `value` must match GreenLand.Application.Features.Hr.Reports.EmployeeReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.employee.types.*` in the i18n catalogs. */
export const EMPLOYEE_REPORT_TYPES = [
  { value: 1, translationKey: 'master' },
  { value: 2, translationKey: 'newHires' },
  { value: 3, translationKey: 'terminations' },
  { value: 4, translationKey: 'status' },
  { value: 5, translationKey: 'ageDistribution' },
  { value: 6, translationKey: 'serviceDuration' },
  { value: 7, translationKey: 'employmentTypes' },
  { value: 8, translationKey: 'departmentDistribution' },
  { value: 9, translationKey: 'gradeDistribution' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.WorkforceReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.workforce.types.*` in the i18n catalogs. */
export const WORKFORCE_REPORT_TYPES = [
  { value: 1, translationKey: 'headcount' },
  { value: 2, translationKey: 'fte' },
  { value: 3, translationKey: 'vacancies' },
  { value: 4, translationKey: 'turnover' },
  { value: 5, translationKey: 'retention' },
  { value: 6, translationKey: 'absenteeism' },
  { value: 7, translationKey: 'workforceDemand' },
  { value: 8, translationKey: 'skillGaps' },
  { value: 9, translationKey: 'workforceCost' },
  { value: 10, translationKey: 'laborCostPerDepartment' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.CredentialingReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.credentialing.types.*` in the i18n catalogs. */
export const CREDENTIALING_REPORT_TYPES = [
  { value: 1, translationKey: 'expiringCredentials' },
  { value: 2, translationKey: 'expiredLicenses' },
  { value: 3, translationKey: 'missingCredentials' },
  { value: 4, translationKey: 'verificationStatus' },
  { value: 5, translationKey: 'privilegeStatus' },
  { value: 6, translationKey: 'credentialCompliance' },
  { value: 7, translationKey: 'fppe' },
  { value: 8, translationKey: 'oppe' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.AttendanceReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.attendance.types.*` in the i18n catalogs. */
export const ATTENDANCE_REPORT_TYPES = [
  { value: 1, translationKey: 'dailyAttendance' },
  { value: 2, translationKey: 'lateEmployees' },
  { value: 3, translationKey: 'earlyLeave' },
  { value: 4, translationKey: 'absence' },
  { value: 5, translationKey: 'missingPunch' },
  { value: 6, translationKey: 'overtime' },
  { value: 7, translationKey: 'attendanceAdjustments' },
  { value: 8, translationKey: 'departmentAttendance' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.RosterReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.roster.types.*` in the i18n catalogs. */
export const ROSTER_REPORT_TYPES = [
  { value: 1, translationKey: 'staffCoverage' },
  { value: 2, translationKey: 'skillMix' },
  { value: 3, translationKey: 'understaffing' },
  { value: 4, translationKey: 'overstaffing' },
  { value: 5, translationKey: 'openShifts' },
  { value: 6, translationKey: 'shiftSwaps' },
  { value: 7, translationKey: 'overtimeRisk' },
  { value: 8, translationKey: 'restRuleViolations' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.LeaveReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.leave.types.*` in the i18n catalogs. */
export const LEAVE_REPORT_TYPES = [
  { value: 1, translationKey: 'leaveBalance' },
  { value: 2, translationKey: 'leaveUtilization' },
  { value: 3, translationKey: 'leaveLiability' },
  { value: 4, translationKey: 'absence' },
  { value: 5, translationKey: 'carryForward' },
  { value: 6, translationKey: 'expiringLeave' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.PayrollReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.payroll.types.*` in the i18n catalogs. */
export const PAYROLL_REPORT_TYPES = [
  { value: 1, translationKey: 'payrollRegister' },
  { value: 2, translationKey: 'payrollSummary' },
  { value: 3, translationKey: 'payrollVariance' },
  { value: 4, translationKey: 'salaryComponents' },
  { value: 5, translationKey: 'allowances' },
  { value: 6, translationKey: 'deductions' },
  { value: 7, translationKey: 'overtime' },
  { value: 8, translationKey: 'bankPayment' },
  { value: 9, translationKey: 'tax' },
  { value: 10, translationKey: 'socialSecurity' },
  { value: 11, translationKey: 'employerContributions' },
  { value: 12, translationKey: 'costCenterPayroll' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.PerformanceReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.performance.types.*` in the i18n catalogs. */
export const PERFORMANCE_REPORT_TYPES = [
  { value: 1, translationKey: 'ratingDistribution' },
  { value: 2, translationKey: 'goalAchievement' },
  { value: 3, translationKey: 'departmentPerformance' },
  { value: 4, translationKey: 'calibration' },
  { value: 5, translationKey: 'highPerformers' },
  { value: 6, translationKey: 'lowPerformers' },
  { value: 7, translationKey: 'pip' },
] as const;

/** `value` must match GreenLand.Application.Features.Hr.Reports.TrainingReportType exactly (sent as an integer).
 * `translationKey` maps to `reports.training.types.*` in the i18n catalogs. */
export const TRAINING_REPORT_TYPES = [
  { value: 1, translationKey: 'mandatoryTrainingCompliance' },
  { value: 2, translationKey: 'courseCompletion' },
  { value: 3, translationKey: 'expiringTraining' },
  { value: 4, translationKey: 'missingTraining' },
  { value: 5, translationKey: 'trainingCost' },
  { value: 6, translationKey: 'employeeTrainingHistory' },
] as const;
