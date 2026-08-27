namespace GreenLand.Application.Features.Inventory.Dashboard.DTOs;

public sealed record WarehouseStockMovementDto(
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal TotalInboundQuantity,
    decimal TotalOutboundQuantity,
    decimal NetChange);

public sealed record StockMovementByWarehouseReportDto(
    int MonthsBack,
    IReadOnlyList<WarehouseStockMovementDto> Warehouses);
