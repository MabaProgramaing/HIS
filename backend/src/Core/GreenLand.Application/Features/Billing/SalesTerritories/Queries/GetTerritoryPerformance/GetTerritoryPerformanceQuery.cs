using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTerritories.DTOs;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Queries.GetTerritoryPerformance;

public sealed record GetTerritoryPerformanceQuery(Guid SalesTerritoryId, Guid FiscalPeriodId) : IQuery<Result<TerritoryPerformanceDto>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-territories:read";
}
