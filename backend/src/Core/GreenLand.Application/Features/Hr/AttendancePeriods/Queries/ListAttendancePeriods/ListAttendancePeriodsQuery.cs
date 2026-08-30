using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.AttendancePeriods.DTOs;
using GreenLand.Domain.Entities.Hr;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Queries.ListAttendancePeriods;

public sealed record ListAttendancePeriodsQuery(Guid? FacilityId, AttendancePeriodStatus? Status) : IQuery<Result<IReadOnlyList<AttendancePeriodDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:read";
}
