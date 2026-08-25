namespace GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;

public sealed record PurchaseOrderLineDto(
    Guid Id, Guid ItemId, string ItemCode, decimal OrderedQuantity, decimal ReceivedQuantity, decimal? BonusQuantity, decimal? UnitCost);
