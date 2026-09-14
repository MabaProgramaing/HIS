using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Commands.VoidWarehouseTransfer;

/// <summary>
/// Voids a Completed warehouse transfer: posts the inverse TransferOut/TransferIn ledger pair per
/// line -- what was TransferIn at the destination becomes a TransferOut back to the source, and
/// vice versa -- and flips the transfer's status to Voided. Never edits or deletes the original
/// transfer, its lines, or the original ledger legs. Uses the same permission as creating a
/// transfer (there's no separate transfers:void code), matching how CancelPurchaseOrder reuses
/// purchase-orders:write rather than minting a new code for a lifecycle-ending action.
/// </summary>
public sealed record VoidWarehouseTransferCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:transfers:write";

    public string EntityName => "WarehouseTransfer";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.WarehouseTransfer;
}
