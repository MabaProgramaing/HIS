using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Ledger.DTOs;

namespace GreenLand.Application.Features.Inventory.Ledger.Queries.ListInventoryTransactions;

public sealed record ListInventoryTransactionsQuery(
    Guid? ItemId,
    Guid? WarehouseId,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<InventoryTransactionDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:ledger:read";
}
