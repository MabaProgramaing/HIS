namespace GreenLand.Application.Features.Hr.Reports;

/// <summary>The Leave Reports spec §112 lists.</summary>
public enum LeaveReportType
{
    LeaveBalance = 1,
    LeaveUtilization = 2,
    LeaveLiability = 3,
    Absence = 4,
    CarryForward = 5,
    ExpiringLeave = 6
}
