namespace GreenLand.Application.Features.Inventory.Reports.DTOs;

public enum ShortageSeverity
{
    Critical,
    High,
    Medium,
    Low
}

public sealed record SuggestedSupplierDto(
    Guid SupplierId,
    string SupplierName,
    string? SupplierArabicName,
    DateTimeOffset LastOrderedAt,
    int OrderCount,
    decimal TotalQuantityOrdered,
    bool IsPrimary);

public sealed record WarehouseShortageLineDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal QuantityOnHand,
    decimal MinQuantity,
    decimal ShortageQuantity,
    ShortageSeverity Severity,
    IReadOnlyList<SuggestedSupplierDto> SuggestedSuppliers);

public sealed record WarehouseShortageSummaryDto(
    int TotalRows,
    int CriticalCount,
    int HighCount,
    int MediumCount,
    int LowCount,
    decimal TotalShortageQuantity);

public sealed record WarehouseShortageReportDto(
    WarehouseShortageSummaryDto Summary,
    IReadOnlyList<WarehouseShortageLineDto> Lines);
