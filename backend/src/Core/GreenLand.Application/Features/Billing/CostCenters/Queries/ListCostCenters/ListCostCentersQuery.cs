using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.CostCenters.DTOs;

namespace GreenLand.Application.Features.Billing.CostCenters.Queries.ListCostCenters;

public sealed record ListCostCentersQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<CostCenterDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:cost-centers:read";
}
