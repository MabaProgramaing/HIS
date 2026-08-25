using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;

public sealed record PostInventoryTransactionCommand(
    InventoryTransactionType Type,
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    Guid? LocationId,
    string? ReferenceNumber,
    string? ReasonCode) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:ledger:write";
}
