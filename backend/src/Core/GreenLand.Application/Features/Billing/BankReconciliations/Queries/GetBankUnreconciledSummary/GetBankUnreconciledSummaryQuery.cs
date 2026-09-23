using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.BankReconciliations.DTOs;

namespace GreenLand.Application.Features.Billing.BankReconciliations.Queries.GetBankUnreconciledSummary;

/// <summary>Spec §115's "Bank unreconciled" figure: across every bank account, every transaction that
/// has never been matched into any <c>BankReconciliation</c>'s own statement lines -- unlike
/// <c>GetBankReconciliationQuery</c>, which reports "outstanding" transactions as of one specific
/// reconciliation's own statement date, this is the current, global picture across all bank accounts
/// at once, the input a Reconciliation Center dashboard needs.</summary>
public sealed record GetBankUnreconciledSummaryQuery : IQuery<Result<BankUnreconciledSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "billing:bank-reconciliations:read";
}
