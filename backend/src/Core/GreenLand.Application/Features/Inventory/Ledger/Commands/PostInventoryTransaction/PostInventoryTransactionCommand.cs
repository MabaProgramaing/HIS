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
    string? ReasonCode,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null,
    Guid? DestinationWarehouseId = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:ledger:write";

    public string EntityName => "InventoryTransaction";
}
