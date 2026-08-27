using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetTurnoverAnalytics;

public sealed record GetTurnoverAnalyticsQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? FacilityId = null) : IQuery<Result<TurnoverAnalyticsDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
