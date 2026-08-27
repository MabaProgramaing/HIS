using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Commands.CreateGoodsReceipt;

/// <summary>
/// Quantity is entered either directly in the item's base UOM (Quantity) or in cartons
/// (QuantityInCartons), never both -- the handler converts cartons to base UOM using the item's
/// Item.UnitsPerCarton, and rejects the line if a carton quantity is given for an item with no
/// conversion factor defined. BonusQuantity is the portion of the receipt that is free-of-charge
/// bonus stock; it is included in the over-receipt check against OrderedQuantity + line.BonusQuantity.
/// </summary>
public sealed record CreateGoodsReceiptLineInput(
    Guid PurchaseOrderLineId,
    decimal? Quantity = null,
    decimal? QuantityInCartons = null,
    decimal? BonusQuantity = null,
    string? LotNumber = null,
    DateOnly? ExpiryDate = null,
    decimal? UnitCost = null);

public sealed record CreateGoodsReceiptCommand(
    Guid PurchaseOrderId,
    string? ReferenceNumber,
    IReadOnlyList<CreateGoodsReceiptLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction
{
    public string PermissionCode => "inventory:goods-receipts:write";

    public string EntityName => "GoodsReceipt";
}
