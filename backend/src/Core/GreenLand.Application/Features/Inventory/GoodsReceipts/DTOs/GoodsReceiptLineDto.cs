using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

public sealed record GoodsReceiptLineDto(
    Guid Id,
    Guid PurchaseOrderLineId,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal Quantity,
    decimal? BonusQuantity,
    decimal? UnitCost,
    string? LotNumber,
    DateOnly? ExpiryDate,
    DateOnly? ManufacturingDate,
    Guid? ManufacturerId,
    string? ManufacturerName,
    string? CountryOfOrigin,
    Guid? LocationId,
    string? LocationName,
    Guid? StockLotId,
    StockStatus ReceivedIntoStatus,
    decimal LandedCostPerUnit = 0m,
    decimal? LandedUnitCost = null);
