using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetDataQualityDashboard;

public sealed record GetDataQualityDashboardQuery(Guid? FacilityId) : IQuery<Result<DataQualityDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
