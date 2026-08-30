using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Queries.GetAttendancePeriodById;

public sealed record GetAttendancePeriodByIdQuery(Guid Id) : IQuery<Result<AttendancePeriodDto>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:read";
}
