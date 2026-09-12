using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.ReverseInventoryTransaction;

public sealed record ReverseInventoryTransactionCommand(Guid TransactionId, string ReasonCode) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:ledger:write";

    public string EntityName => "InventoryTransaction";

    public string? EntityId => TransactionId.ToString();

    public Guid DocumentId => TransactionId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryTransaction;
}
