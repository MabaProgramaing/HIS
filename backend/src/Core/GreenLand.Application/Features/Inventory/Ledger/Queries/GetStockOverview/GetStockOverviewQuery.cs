using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockOverview;

public sealed record GetStockOverviewQuery(string? Search, Guid? WarehouseId, bool ExcludeZeroBalance = true)
    : IQuery<Result<IReadOnlyList<StockOverviewLineDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:ledger:read";
}
