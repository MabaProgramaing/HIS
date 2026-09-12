using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.PostInventoryTransaction;

public sealed record PostInventoryTransactionCommand(
    InventoryTransactionType Type,
    Guid ItemId,
    Guid WarehouseId,
    decimal Quantity,
    Guid? LocationId,
    string? ReferenceNumber,
    string? ReasonCode,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null,
    Guid? DestinationWarehouseId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:ledger:write";

    public string EntityName => "InventoryTransaction";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId, DestinationWarehouseId];
}
