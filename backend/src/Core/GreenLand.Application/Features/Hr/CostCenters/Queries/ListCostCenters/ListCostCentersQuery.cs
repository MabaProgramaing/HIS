using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CostCenters.DTOs;

namespace GreenLand.Application.Features.Hr.CostCenters.Queries.ListCostCenters;

public sealed record ListCostCentersQuery(
    Guid? FacilityId = null,
    string? Search = null,
    bool IncludeInactive = false,
    int PageNumber = 1,
    int PageSize = 20) : IQuery<Result<PagedResult<CostCenterDto>>>, IRequirePermission
{
    public string PermissionCode => "hr:cost-centers:read";
}
