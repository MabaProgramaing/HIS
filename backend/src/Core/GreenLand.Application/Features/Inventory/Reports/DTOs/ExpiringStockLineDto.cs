namespace GreenLand.Application.Features.Inventory.Reports.DTOs;

public sealed record ExpiringStockLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? LotNumber,
    DateOnly ExpiryDate,
    int DaysUntilExpiry,
    decimal QuantityOnHand);

public sealed record ExpiringStockReportDto(int TotalRows, IReadOnlyList<ExpiringStockLineDto> Lines);
