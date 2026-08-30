using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Hr.AttendancePeriods.Commands.CreateAttendancePeriod;

public sealed record CreateAttendancePeriodCommand(Guid FacilityId, DateOnly PeriodStart, DateOnly PeriodEnd)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "hr:attendance:write";
}
