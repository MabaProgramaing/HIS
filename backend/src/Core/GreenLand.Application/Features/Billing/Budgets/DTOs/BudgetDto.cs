namespace GreenLand.Application.Features.Billing.Budgets.DTOs;

public sealed record BudgetDto(Guid Id, string Code, string Name, Guid FiscalYearId, string FiscalYearCode, string Version);

public sealed record BudgetLineDto(
    Guid Id,
    Guid BudgetId,
    Guid AccountId,
    string AccountCode,
    Guid? CostCenterId,
    string? CostCenterCode,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    decimal BudgetedAmount);

public sealed record BudgetVsActualLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    Guid? CostCenterId,
    string? CostCenterCode,
    decimal BudgetedAmount,
    decimal ActualAmount,
    decimal VarianceAmount,
    decimal? VariancePercentage);
