using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetAccountActivity;

/// <summary>Spec §75/§151 drill-down: every Posted/Reversed Journal Entry line for one account within a date
/// range -- the step between a financial statement's account row and the source document that caused it.
/// Each line carries the entry's own <c>SourceType</c>/<c>SourceId</c> (spec §87), which names the document
/// that posted it (a Sales Invoice, a Customer Payment, ...) when the entry did not originate as a hand-keyed
/// journal entry.</summary>
/// <param name="CompanyId">Only lines tagged with this company (spec §47); null for every company.</param>
/// <param name="BranchId">Only lines tagged with this branch; null for every branch.</param>
public sealed record GetAccountActivityQuery(Guid AccountId, DateOnly From, DateOnly To, Guid? CompanyId = null, Guid? BranchId = null)
    : IQuery<Result<AccountActivityDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
