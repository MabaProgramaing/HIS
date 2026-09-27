namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record IncomeStatementLineDto(Guid AccountId, string AccountCode, string AccountName, decimal Amount);

public sealed record IncomeStatementDto(
    Guid FiscalYearId,
    string FiscalYearName,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    IReadOnlyList<IncomeStatementLineDto> Revenue,
    decimal TotalRevenue,
    IReadOnlyList<IncomeStatementLineDto> Expenses,
    decimal TotalExpenses,
    decimal? NetIncome,
    string? ReportingCurrencyCode = null,
    decimal? TotalRevenueReportingCurrency = null,
    decimal? TotalExpensesReportingCurrency = null,
    decimal? NetIncomeReportingCurrency = null);
