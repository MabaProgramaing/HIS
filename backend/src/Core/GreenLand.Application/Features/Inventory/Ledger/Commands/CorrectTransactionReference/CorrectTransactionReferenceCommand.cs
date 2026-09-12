using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.Ledger.Commands.CorrectTransactionReference;

/// <summary>
/// Corrects only the ReferenceNumber/ReasonCode metadata on an already-posted transaction (e.g. a typo
/// in a requisition slip number). Quantity, Type, ItemId, and WarehouseId remain fully immutable --
/// a mistake in any of those still requires reversing and reposting -- see
/// <see cref="Domain.Entities.Inventory.InventoryTransaction.CorrectReference"/> for the narrow mutator
/// this command calls.
/// </summary>
public sealed record CorrectTransactionReferenceCommand(Guid TransactionId, string? NewReferenceNumber, string? NewReasonCode)
    : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:ledger:write";

    public string EntityName => "InventoryTransaction";

    public string? EntityId => TransactionId.ToString();

    public Guid DocumentId => TransactionId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.InventoryTransaction;
}
