using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

public sealed record CreateGoodsReceiptLineInput(
    Guid PurchaseOrderLineId,
    decimal Quantity,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null);

public sealed record CreateGoodsReceiptCommand(
    Guid PurchaseOrderId,
    string? ReferenceNumber,
    IReadOnlyList<CreateGoodsReceiptLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:goods-receipts:write";
}
