using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.Attendance.Commands.RecalculateAttendance;

/// <summary>Explicitly (re)runs the Attendance Engine for one employee over a date range -- the same
/// real, synchronously-callable "engine" shape as <c>GetExpiringCredentialsQuery</c>, not a background
/// job. Also invoked inline, one day at a time, right after a punch is ingested or an adjustment is
/// applied, so this command is for backfills and manual re-runs.</summary>
public sealed record RecalculateAttendanceCommand(Guid EmployeeId, DateOnly DateFrom, DateOnly DateTo) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
