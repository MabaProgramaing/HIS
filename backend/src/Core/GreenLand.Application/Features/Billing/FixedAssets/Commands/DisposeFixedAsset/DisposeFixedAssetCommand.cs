using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.DisposeFixedAsset;

/// <summary>Writes an asset off the books entirely (spec §37 Write-Off -- the simplest disposal;
/// Sale/Revaluation/Impairment/Transfer/Split/Merge are documented follow-ups). Posts Dr Accumulated
/// Depreciation (clearing whatever's built up), Dr the caller-chosen Loss on Disposal account (the
/// remaining net book value), Cr the asset's own cost account for the full original cost -- either
/// debit line is omitted if it would be zero (e.g. a never-depreciated or fully-depreciated asset).</summary>
public sealed record DisposeFixedAssetCommand(Guid FixedAssetId, Guid FiscalPeriodId, DateOnly DisposalDate, Guid LossOnDisposalAccountId, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
