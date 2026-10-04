using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetBalanceSheet;

/// <summary>Spec §6 Financial Statements. Assets/Liabilities/Equity, cumulative from fiscal-year
/// start through the given period -- same underlying activity Trial Balance computes, just split
/// into sections and each account's balance shown on its own natural (positive-when-healthy) side
/// rather than a raw debit-minus-credit figure. A known, deliberate gap: this system has no
/// period-end closing/rollforward yet (spec §116-119, not built), so a Balance Sheet account's
/// figure here only reflects activity within *this one fiscal year* -- there is no prior-year
/// carry-forward once a second fiscal year exists. Correct today (this system only has one fiscal
/// year of demo data); a real multi-year deployment would need Opening Balances (spec §5) first.</summary>
/// <param name="CompanyId">One group company's own statement (spec §47); null for all companies together.</param>
/// <param name="ReportingCurrencyCode">Also translate the section totals into this currency (spec §44); defaults to
/// the filtered company's own configured reporting currency when left null.</param>
public sealed record GetBalanceSheetQuery(Guid FiscalPeriodId, Guid? CompanyId = null, string? ReportingCurrencyCode = null)
    : IQuery<Result<BalanceSheetDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
