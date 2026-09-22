namespace GreenLand.Application.Features.Billing.Budgets.DTOs;

/// <param name="IsSuperseded">Replaced by a revision: history now, no longer changed and no longer counted.</param>
/// <param name="IsControlling">Whether Budget Control adds this budget up: not a forecast and not superseded.</param>
public sealed record BudgetDto(
    Guid Id, string Code, string Name, Guid FiscalYearId, string FiscalYearCode, string Version,
    Guid? SourceBudgetId, bool IsSuperseded, bool IsControlling);

public sealed record BudgetLineDto(
    Guid Id,
    Guid BudgetId,
    Guid AccountId,
    string AccountCode,
    Guid? CostCenterId,
    string? CostCenterCode,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    decimal BudgetedAmount,
    Guid? DepartmentId,
    string? DepartmentCode,
    Guid? BranchId,
    string? BranchCode,
    Guid? ProjectId,
    string? ProjectCode);

public sealed record BudgetVsActualLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    Guid? CostCenterId,
    string? CostCenterCode,
    decimal BudgetedAmount,
    decimal ActualAmount,
    decimal VarianceAmount,
    decimal? VariancePercentage,
    Guid? DepartmentId,
    string? DepartmentCode,
    Guid? BranchId,
    string? BranchCode,
    Guid? ProjectId,
    string? ProjectCode);
