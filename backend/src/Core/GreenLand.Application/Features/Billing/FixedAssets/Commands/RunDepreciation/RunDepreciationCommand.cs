using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RunDepreciation;

/// <summary>Posts one period's straight-line depreciation for an asset (spec §38) -- Dr Depreciation
/// Expense, Cr Accumulated Depreciation. The amount is clamped to whatever's left above the asset's
/// residual value, so the final run of an asset's useful life never depreciates past it even if
/// <c>UsefulLifeMonths</c> doesn't divide the depreciable base evenly.</summary>
/// <param name="UnitsProduced">What the asset was used for in the period; required for a units-of-production asset, ignored otherwise.</param>
public sealed record RunDepreciationCommand(Guid FixedAssetId, Guid FiscalPeriodId, DateOnly PeriodEndDate, decimal? UnitsProduced = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
