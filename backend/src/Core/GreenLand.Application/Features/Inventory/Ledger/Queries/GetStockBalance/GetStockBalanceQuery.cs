using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;

public sealed record GetStockBalanceQuery(Guid ItemId, Guid WarehouseId) : IQuery<Result<StockBalanceDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:ledger:read";
}
