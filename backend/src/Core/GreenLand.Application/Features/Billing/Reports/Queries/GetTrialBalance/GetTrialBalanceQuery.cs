using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetTrialBalance;

/// <summary>Spec §6 Financial Statements -- the first and most basic one: for every account with any
/// activity, the cumulative debit/credit totals from every Posted or Reversed Journal Entry (spec §3)
/// in the fiscal year up to and including the given period. Cumulative from year-start rather than
/// just this one period's isolated movement, matching how a real trial balance always works --
/// otherwise a balance-sheet account's Trial Balance figure would reset to zero every period, which
/// isn't what "balance" means. Reversed entries are included deliberately alongside Posted ones: the
/// original entry's own lines are still real historical postings -- only a *later*, separate
/// reversing entry offsets them, so excluding a Reversed entry's lines while including its reversal's
/// would double-count the correction instead of netting it to zero.</summary>
/// <param name="CompanyId">One group company's own statement (spec §47); null for all companies together.</param>
/// <param name="ReportingCurrencyCode">Also translate the totals into this currency (spec §44); defaults to the
/// filtered company's own configured reporting currency when left null.</param>
public sealed record GetTrialBalanceQuery(Guid FiscalPeriodId, Guid? CompanyId = null, string? ReportingCurrencyCode = null)
    : IQuery<Result<TrialBalanceDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
