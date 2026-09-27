namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record CashFlowLineDto(Guid AccountId, string AccountCode, string AccountName, decimal Amount);

public sealed record CashFlowStatementDto(
    Guid FiscalYearId,
    string FiscalYearName,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    IReadOnlyList<CashFlowLineDto> OperatingActivities,
    decimal NetOperatingCashFlow,
    IReadOnlyList<CashFlowLineDto> InvestingActivities,
    decimal NetInvestingCashFlow,
    IReadOnlyList<CashFlowLineDto> FinancingActivities,
    decimal NetFinancingCashFlow,
    IReadOnlyList<CashFlowLineDto> UncategorizedActivities,
    decimal NetUncategorizedCashFlow,
    decimal NetChangeInCash,
    decimal BeginningCash,
    decimal EndingCash,
    string? ReportingCurrencyCode = null,
    decimal? NetChangeInCashReportingCurrency = null,
    decimal? BeginningCashReportingCurrency = null,
    decimal? EndingCashReportingCurrency = null);
