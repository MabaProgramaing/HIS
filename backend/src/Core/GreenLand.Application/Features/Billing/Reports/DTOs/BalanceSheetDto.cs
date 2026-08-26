namespace GreenLand.Application.Features.Billing.Reports.DTOs;

public sealed record BalanceSheetLineDto(Guid AccountId, string AccountCode, string AccountName, decimal Balance);

public sealed record BalanceSheetDto(
    Guid FiscalYearId,
    string FiscalYearName,
    Guid FiscalPeriodId,
    string FiscalPeriodName,
    IReadOnlyList<BalanceSheetLineDto> Assets,
    decimal TotalAssets,
    IReadOnlyList<BalanceSheetLineDto> Liabilities,
    decimal TotalLiabilities,
    IReadOnlyList<BalanceSheetLineDto> Equity,
    decimal TotalEquity);
