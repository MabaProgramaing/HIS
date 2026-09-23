using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.Reports.DTOs;

namespace GreenLand.Application.Features.Billing.Reports.Queries.GetFixedAssetReconciliation;

/// <summary>Spec §88/§115 Subledger to GL Reconciliation, the Fixed Asset side: for each Asset
/// account and each Accumulated Depreciation account actually used by an Active fixed asset, compares
/// the register's own total (acquisition cost for the Asset side; accumulated depreciation plus
/// accumulated impairment for the contra side) against that account's own cumulative GL balance, both
/// as of right now -- the same shape the AR/AP reconciliation queries already establish. Disposed
/// assets are excluded from the register side deliberately: their own Dispose/Sell posting already
/// zeroed out their net GL effect, so counting them again here would manufacture a difference that
/// was never real, the same reasoning AR/AP reconciliation already applies by only counting open
/// invoices.</summary>
public sealed record GetFixedAssetReconciliationQuery : IQuery<Result<FixedAssetReconciliationDto>>, IRequirePermission
{
    public string PermissionCode => "billing:journal-entries:read";
}
