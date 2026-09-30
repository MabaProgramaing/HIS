using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.VoidGoodsReceipt;

/// <summary>
/// Voids a Posted goods receipt: posts one reversing Issue InventoryTransaction per line (undoing
/// exactly the Receipt legs CreateGoodsReceiptCommandHandler posted) and flips the receipt's status
/// to Voided. Never edits or deletes the original receipt or its lines, or the original Receipt
/// transactions -- the ledger stays append-only. Uses the same permission as confirming a receipt
/// (there's no separate goods-receipts:void code), matching how CancelPurchaseOrder reuses
/// purchase-orders:write rather than minting a new code for a lifecycle-ending action.
/// </summary>
public sealed record VoidGoodsReceiptCommand(Guid Id) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:goods-receipts:write";

    public string EntityName => "GoodsReceipt";

    public string? EntityId => Id.ToString();

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.GoodsReceipt;
}
