using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetApReconciliation;

/// <summary>Mirrors <c>GetArReconciliationQuery</c> for the AP side (spec §88): compares the AP
/// subledger (every Posted/PartiallyPaid Purchase Invoice's current balance) against each Accounts
/// Payable account's own cumulative GL balance, both as of right now.</summary>
public sealed record GetApReconciliationQuery : IQuery<Result<ApReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
