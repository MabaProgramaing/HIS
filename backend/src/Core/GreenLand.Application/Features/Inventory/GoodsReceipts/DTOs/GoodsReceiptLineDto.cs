namespace GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

public sealed record GoodsReceiptLineDto(
    Guid Id, Guid PurchaseOrderLineId, Guid ItemId, string ItemCode, decimal Quantity, decimal? BonusQuantity, decimal? UnitCost);
