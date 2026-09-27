using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetCashFlowStatement;

/// <summary>Spec §6 Financial Statements, direct method: classifies every Journal Entry line that
/// isn't itself on a cash/bank account (<see cref="Domain.Entities.Billing.Account.IsCashAccount"/>),
/// but whose entry also moved cash, into Operating/Investing/Financing (or Uncategorized, for an
/// account nobody has tagged with a <see cref="Domain.Entities.Billing.CashFlowCategory"/> yet) --
/// cumulative from fiscal-year start through the given period, same scope as Trial Balance/Balance
/// Sheet/Income Statement. Shares the same known gap as Balance Sheet: with no Opening Balances
/// (spec §5) or period-end closing (§116-119) yet, <c>BeginningCash</c> is always zero -- correct
/// for this system's single fiscal year of demo data, wrong the moment a second fiscal year needs
/// its own beginning cash carried forward from the first.</summary>
/// <param name="CompanyId">One group company's own statement (spec §47); null for all companies together.</param>
/// <param name="ReportingCurrencyCode">Also translate the cash totals into this currency (spec §44); defaults to the
/// filtered company's own configured reporting currency when left null.</param>
public sealed record GetCashFlowStatementQuery(Guid FiscalPeriodId, Guid? CompanyId = null, string? ReportingCurrencyCode = null)
    : IQuery<Result<CashFlowStatementDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
