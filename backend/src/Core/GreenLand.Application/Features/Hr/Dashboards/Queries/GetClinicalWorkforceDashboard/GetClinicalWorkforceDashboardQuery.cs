using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Dashboards.DTOs;

namespace GreenLand.Application.Features.Hr.Dashboards.Queries.GetClinicalWorkforceDashboard;

public sealed record GetClinicalWorkforceDashboardQuery(
    DateOnly PeriodStart,
    DateOnly PeriodEnd,
    Guid? FacilityId = null) : IQuery<Result<ClinicalWorkforceDashboardDto>>, IRequirePermission
{
    public string PermissionCode => "hr:dashboards:read";
}
