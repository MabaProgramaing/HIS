namespace GreenLand.Application.Features.Inventory.Reports.DTOs;

public sealed record ExpiringStockLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    string? LotNumber,
    DateOnly ExpiryDate,
    int DaysUntilExpiry,
    decimal QuantityOnHand);

public sealed record ExpiringStockReportDto(int TotalRows, IReadOnlyList<ExpiringStockLineDto> Lines);
