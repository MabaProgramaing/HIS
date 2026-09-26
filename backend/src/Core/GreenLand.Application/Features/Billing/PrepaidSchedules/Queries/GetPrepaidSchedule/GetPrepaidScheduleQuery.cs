using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PrepaidSchedules.DTOs;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.GetPrepaidSchedule;

public sealed record GetPrepaidScheduleQuery(Guid Id) : IQuery<Result<PrepaidScheduleDto>>, IRequirePermission
{
    public string PermissionCode => "billing:prepaid-schedules:read";
}
