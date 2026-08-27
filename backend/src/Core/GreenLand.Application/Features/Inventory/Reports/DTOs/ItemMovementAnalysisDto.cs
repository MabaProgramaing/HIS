namespace GreenLand.Application.Features.Inventory.Reports.DTOs;

public sealed record MonthlyMovementDto(
    int Year,
    int Month,
    decimal ReceivedQuantity,
    decimal IssuedQuantity,
    decimal AdjustedQuantity,
    decimal EndOfMonthBalance);

public sealed record WarehouseMovementBreakdownDto(
    Guid WarehouseId,
    string WarehouseCode,
    string WarehouseName,
    string? WarehouseArabicName,
    decimal QuantityOnHand,
    decimal PeriodReceived,
    decimal PeriodIssued);

public sealed record ItemMovementAnalysisDto(
    Guid ItemId,
    string ItemCode,
    string ItemName,
    string? ItemArabicName,
    int MonthsAnalyzed,
    decimal CurrentStockOnHand,
    decimal AverageDailyIssueQuantity,
    decimal? DaysOfStockRemaining,
    decimal TurnoverRate,
    decimal TotalIssuedInPeriod,
    decimal TotalReceivedInPeriod,
    decimal PeriodOverPeriodIssueTrendPercent,
    int? PeakIssueMonth,
    int? PeakIssueYear,
    decimal PeakIssueQuantity,
    IReadOnlyList<MonthlyMovementDto> MonthlyBreakdown,
    IReadOnlyList<WarehouseMovementBreakdownDto> WarehouseBreakdown);
