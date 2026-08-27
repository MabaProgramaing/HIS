namespace GreenLand.Application.Features.Inventory.Ledger.DTOs;

public sealed record StockOverviewLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal QuantityOnHand);
