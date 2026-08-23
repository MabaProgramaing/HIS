using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.CostCenters.DTOs;

namespace GreenLand.Application.Features.Hr.CostCenters.Queries.GetCostCenterById;

public sealed record GetCostCenterByIdQuery(Guid Id) : IQuery<Result<CostCenterDto>>, IRequirePermission
{
    public string PermissionCode => "hr:cost-centers:read";
}
