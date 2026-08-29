using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.SplitFixedAsset;

/// <summary>Divides one Active asset with no depreciation/impairment/revaluation history yet into
/// two or more independently-tracked assets (spec §37 Asset Split). Each part inherits the
/// original's own GL accounts, acquisition date, and cost center; the parts' own
/// <see cref="SplitFixedAssetPart.AcquisitionCost"/> values must sum exactly to the original's
/// current acquisition cost. Posts no Journal Entry -- the total booked cost is unchanged, only how
/// it is subdivided across asset records, the same "nothing posts to the GL" reasoning
/// <c>TransferFixedAssetCommand</c> already follows.</summary>
public sealed record SplitFixedAssetCommand(Guid FixedAssetId, IReadOnlyList<SplitFixedAssetPart> Parts)
    : ICommand<Result<IReadOnlyList<Guid>>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}

public sealed record SplitFixedAssetPart(
    string Code,
    string Name,
    string? SerialNumber,
    decimal AcquisitionCost,
    decimal ResidualValue,
    int UsefulLifeMonths,
    DateOnly DepreciationStartDate);
