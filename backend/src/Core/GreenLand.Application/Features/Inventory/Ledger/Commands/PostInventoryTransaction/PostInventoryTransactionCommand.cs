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
    Guid? DestinationWarehouseId = null,
    string? OverrideReason = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand
{
    public string PermissionCode => "inventory:ledger:write";

    /// <summary>Held by nobody until an administrator grants it: issuing from an expired lot is an exception with a name on it.</summary>
    public const string IssueExpiredPermissionCode = "inventory:ledger:issue-expired";

    public string EntityName => "InventoryTransaction";

    /// <summary>The override is the part of this row an auditor reads first, so it is in the summary, not only the payload.</summary>
    public string? Summary => string.IsNullOrWhiteSpace(OverrideReason)
        ? $"{Type} of {Quantity} posted for item {ItemId} at warehouse {WarehouseId}{(LotNumber is null ? string.Empty : $" from lot {LotNumber}")}"
        : $"{Type} of {Quantity} posted for item {ItemId} at warehouse {WarehouseId} from lot {LotNumber} -- EXPIRED LOT OVERRIDE: {OverrideReason.Trim()}";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId, DestinationWarehouseId];
}
