using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.Queries.GetTaxReconciliation;

/// <summary>Spec §41 Tax Reconciliation: for each GL account a <c>TaxTransaction</c> has ever
/// posted to, compares what the Tax module itself believes it posted there (summed straight from
/// each transaction's own Journal Entry line) against that account's actual cumulative GL balance
/// (every Posted/Reversed line ever posted to it by anyone, not just the Tax module) -- the same
/// "does the subledger match the ledger" internal control AR/AP Reconciliation already provides,
/// reusing the same <c>AccountReconciliationLineDto</c> shape. Deliberately unbounded by fiscal
/// period, matching AR/AP Reconciliation's own reasoning: both sides need the same cutoff to be
/// comparable, and "right now" is the only cutoff that needs no historical reconstruction.</summary>
public sealed record GetTaxReconciliationQuery : IQuery<Result<TaxReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
