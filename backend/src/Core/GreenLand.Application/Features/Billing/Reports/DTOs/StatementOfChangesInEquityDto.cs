namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record EquityAccountChangeDto(
    Guid AccountId,
    string AccountCode,
    string AccountName,
    decimal BeginningBalance,
    decimal PeriodActivity,
    decimal EndingBalance);

/// <summary>Spec §6's Statement of Changes in Equity. <see cref="NetIncomeForPeriod"/> is shown
/// separately from <see cref="EquityAccounts"/> rather than folded into one of them, because this
/// system has no period-end closing process (spec §116-119) to actually move Net Income into an
/// Equity account -- <see cref="TotalEndingEquity"/> is what the raw Equity accounts show today
/// (the same figure the Balance Sheet's Equity section shows), while
/// <see cref="ImpliedEndingEquityIfClosed"/> is what it would be if Net Income were closed, which is
/// what should actually satisfy the accounting equation against the Balance Sheet.</summary>
public sealed record StatementOfChangesInEquityDto(
    Guid FiscalYearId,
    string FiscalYearName,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    IReadOnlyList<EquityAccountChangeDto> EquityAccounts,
    decimal TotalBeginningEquity,
    decimal TotalPeriodActivity,
    decimal TotalEndingEquity,
    decimal NetIncomeForPeriod,
    decimal ImpliedEndingEquityIfClosed,
    string? ReportingCurrencyCode = null,
    decimal? TotalEndingEquityReportingCurrency = null,
    decimal? ImpliedEndingEquityIfClosedReportingCurrency = null);
