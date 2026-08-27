using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetArReconciliation;

/// <summary>Spec §88 Subledger to GL Reconciliation: for each Accounts Receivable account actually
/// used on a Sales Invoice, compares the AR subledger's total (every Posted/PartiallyPaid invoice's
/// current <c>Balance</c>, right now) against that same account's own cumulative GL balance (every
/// Posted/Reversed Journal Entry line ever posted to it, also right now) -- a real internal-control
/// check, not a snapshot at some past date. Deliberately unbounded by fiscal period, unlike Trial
/// Balance/Balance Sheet/Cash Flow: both sides need the *same* cutoff to be comparable, and "right
/// now" is the only cutoff where the subledger side's running `AmountPaid`/`AmountCredited` totals
/// are actually meaningful without needing every past payment/credit note's own fiscal period to
/// reconstruct a historical balance.</summary>
public sealed record GetArReconciliationQuery : IQuery<Result<ArReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
