using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.GetStockBalance;

public sealed record GetStockBalanceQuery(Guid ItemId, Guid WarehouseId)
    : IQuery<Result<StockBalanceDto>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:ledger:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
