using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RecordAssetImpairment;

/// <summary>Records a one-off impairment write-down against an asset (spec §37) -- the recoverable
/// value has fallen below net book value, independent of the systematic per-period depreciation
/// charge. Posts Dr the caller-chosen <see cref="ImpairmentLossAccountId"/>, Cr the asset's own
/// Accumulated Depreciation account (the same contra-asset account depreciation already uses -- both
/// represent value written off the same original cost). The asset stays Active; this doesn't dispose
/// it. <see cref="ImpairmentAmount"/> cannot exceed the asset's current net book value.</summary>
public sealed record RecordAssetImpairmentCommand(
    Guid FixedAssetId,
    Guid FiscalPeriodId,
    DateOnly ImpairmentDate,
    decimal ImpairmentAmount,
    Guid ImpairmentLossAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
