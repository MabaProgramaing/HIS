using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Regions.DTOs;

namespace GreenLand.Application.Features.Billing.Regions.Queries.ListRegions;

public sealed record ListRegionsQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<RegionDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:regions:read";
}
