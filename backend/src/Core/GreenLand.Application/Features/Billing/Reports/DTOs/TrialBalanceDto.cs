namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record TrialBalanceLineDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    string AccountType,
    string NormalBalance,
    decimal TotalDebit,
    decimal TotalCredit,
    decimal Balance);

public sealed record TrialBalanceDto(
    Guid FiscalYearId,
    string FiscalYearName,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    IReadOnlyList<TrialBalanceLineDto> Lines,
    decimal TotalDebit,
    decimal TotalCredit,
    string? ReportingCurrencyCode = null,
    decimal? TotalDebitReportingCurrency = null,
    decimal? TotalCreditReportingCurrency = null);
