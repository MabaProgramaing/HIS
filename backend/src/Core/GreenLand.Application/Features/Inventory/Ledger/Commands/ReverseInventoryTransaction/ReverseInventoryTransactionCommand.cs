using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;

public sealed record ReverseInventoryTransactionCommand(Guid TransactionId, string ReasonCode) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:ledger:write";

    public string EntityName => "InventoryTransaction";

    public string? EntityId => TransactionId.ToString();
}
