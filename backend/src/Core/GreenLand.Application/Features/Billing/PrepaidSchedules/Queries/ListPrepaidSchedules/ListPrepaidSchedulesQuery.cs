using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PrepaidSchedules.DTOs;

namespace GreenLand.Application.Features.Billing.PrepaidSchedules.Queries.ListPrepaidSchedules;

public sealed record ListPrepaidSchedulesQuery : IQuery<Result<IReadOnlyList<PrepaidScheduleSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:prepaid-schedules:read";
}
