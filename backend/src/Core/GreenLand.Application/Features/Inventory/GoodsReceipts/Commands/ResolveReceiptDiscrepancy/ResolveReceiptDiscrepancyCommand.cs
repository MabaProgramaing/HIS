using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.ResolveReceiptDiscrepancy;

public sealed record ResolveReceiptDiscrepancyCommand(
    Guid GoodsReceiptId,
    Guid DiscrepancyId,
    ReceiptDiscrepancyResolution Resolution,
    string? ResolutionNote) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:goods-receipts:write";

    public string EntityName => "ReceiptDiscrepancy";

    public string? EntityId => DiscrepancyId.ToString();

    public Guid DocumentId => GoodsReceiptId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.GoodsReceipt;
}
