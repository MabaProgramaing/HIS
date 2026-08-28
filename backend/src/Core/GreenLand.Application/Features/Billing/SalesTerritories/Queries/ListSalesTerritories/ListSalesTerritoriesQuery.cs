using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.SalesTerritories.DTOs;

namespace GreenLand.Application.Features.Billing.SalesTerritories.Queries.ListSalesTerritories;

public sealed record ListSalesTerritoriesQuery(bool IncludeInactive) : IQuery<Result<IReadOnlyList<SalesTerritoryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:sales-territories:read";
}
