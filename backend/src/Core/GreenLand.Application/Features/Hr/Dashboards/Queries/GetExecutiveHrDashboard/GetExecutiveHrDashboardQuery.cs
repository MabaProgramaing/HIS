using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboard;

public sealed record GetExecutiveHrDashboardQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? FacilityId = null) : IQuery<Result<ExecutiveHrDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
