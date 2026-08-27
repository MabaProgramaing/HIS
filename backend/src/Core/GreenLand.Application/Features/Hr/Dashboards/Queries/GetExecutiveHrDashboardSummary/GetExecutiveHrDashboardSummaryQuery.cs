using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetExecutiveHrDashboardSummary;

public sealed record GetExecutiveHrDashboardSummaryQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? FacilityId = null) : IQuery<Result<HrReportSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
