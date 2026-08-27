using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetPayrollDashboard;

public sealed record GetPayrollDashboardQuery(
    Guid PayrollRunId,
    int TrendRunCount = 6) : IQuery<Result<PayrollDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
