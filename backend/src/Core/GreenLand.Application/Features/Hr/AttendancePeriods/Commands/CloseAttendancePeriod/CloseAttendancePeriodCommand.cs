using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CloseAttendancePeriod;

public sealed record CloseAttendancePeriodCommand(Guid Id) : ICommand<Result<CloseAttendancePeriodResult>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}

/// <summary>Spec §13.5's "expose unresolved exceptions before payroll cutoff" -- closing always succeeds
/// (the spec says expose, not block), but the caller learns exactly how many missing-punch/unexplained-
/// absence records are still open at the moment the period stops accepting silent changes.</summary>
public sealed record CloseAttendancePeriodResult(Guid Id, int UnresolvedExceptionCount);
