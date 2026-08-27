using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetComplianceDashboard;

public sealed record GetComplianceDashboardQuery(Guid? FacilityId = null) : IQuery<Result<ComplianceDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
