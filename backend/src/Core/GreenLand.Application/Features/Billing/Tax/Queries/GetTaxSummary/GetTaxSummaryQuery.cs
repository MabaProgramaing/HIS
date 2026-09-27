using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Tax.DTOs;

namespace GreenLand.Application.Features.Billing.Tax.Queries.GetTaxSummary;

/// <summary>Total Output Tax, Total Input Tax, and Net Tax Payable (Output minus Input -- spec
/// §41's VAT Report/Tax Payable/Tax Receivable/Tax Summary), cumulative from the fiscal year's
/// start through the given period -- the same convention every other Financial Statement and
/// Budget vs Actual in this system already use. Tax Reconciliation (§41 -- comparing this to the
/// tax accounts' own GL balance) is not part of this slice.</summary>
public sealed record GetTaxSummaryQuery(Guid FiscalPeriodId, Guid? CompanyId = null) : IQuery<Result<TaxSummaryDto>>, IRequirePermission
{
    public string PermissionCode => "billing:tax-transactions:read";
}
