using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodExceptions;

public sealed record GetAttendancePeriodExceptionsQuery(Guid Id) : IQuery<Result<IReadOnlyList<AttendancePeriodExceptionDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:read";
}
