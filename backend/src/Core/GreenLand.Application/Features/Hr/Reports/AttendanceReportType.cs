namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Attendance Reports spec §110 lists.</summary>
public enum AttendanceReportType
{
    DailyAttendance = 1,
    LateEmployees = 2,
    EarlyLeave = 3,
    Absence = 4,
    MissingPunch = 5,
    Overtime = 6,
    AttendanceAdjustments = 7,
    DepartmentAttendance = 8
}
