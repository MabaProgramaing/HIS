namespace GreenLand.Application.Features.Inventory.Dashboard.DTOs;

public sealed record MonthlyConsumptionDto(int Year, int Month, decimal TotalIssuedQuantity);

public sealed record ConsumptionTrendReportDto(
    int MonthsBack,
    Guid? ItemId,
    Guid? WarehouseId,
    IReadOnlyList<MonthlyConsumptionDto> MonthlyTrend);
