using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.ProfitCenters.DTOs;

namespace GreenLand.Application.Features.Billing.ProfitCenters.Queries.ListProfitCenters;

public sealed record ListProfitCentersQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<ProfitCenterDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:profit-centers:read";
}
