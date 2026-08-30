using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.RawAttendance.Queries.GetAttendanceRecalculationBacklog;

public sealed record AttendanceRecalculationBacklogItemDto(Guid EmployeeId, string EmployeeName, DateOnly AttendanceDate, DateTimeOffset DetectedAt);

/// <summary>The admin-visible list behind <c>AttendanceRecalculationBacklogHealthCheck</c>'s count (spec
/// §54) -- an HR admin needs to know *which* employee/date to actually act on (reopen the period, or accept
/// the gap), not just that a number is non-zero.</summary>
public sealed record GetAttendanceRecalculationBacklogQuery : IQuery<Result<List<AttendanceRecalculationBacklogItemDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:read";
}
