using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.ResolveReceiptDiscrepancy;

public sealed record ResolveReceiptDiscrepancyCommand(
    Guid GoodsReceiptId,
    Guid DiscrepancyId,
    ReceiptDiscrepancyResolution Resolution,
    string? ResolutionNote) : ICommand<Result>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:goods-receipts:write";

    public string EntityName => "ReceiptDiscrepancy";
}
