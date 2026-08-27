namespace GreenLand.Application.Features.Inventory.Dashboard.DTOs;

public sealed record TopConsumedItemDto(
    int Rank,
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    decimal TotalQuantityIssued);

public sealed record TopConsumedItemsReportDto(
    int MonthsBack,
    Guid? WarehouseId,
    IReadOnlyList<TopConsumedItemDto> Items);
