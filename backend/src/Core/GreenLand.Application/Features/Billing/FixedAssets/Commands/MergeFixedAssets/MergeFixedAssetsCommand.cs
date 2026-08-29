using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.MergeFixedAssets;

/// <summary>Combines two or more Active assets, none with any depreciation/impairment/revaluation
/// history yet, into one new asset (spec §37 Asset Merge -- itself marked optional in the spec, "إذا
/// لزم"). The sources must share the same three GL accounts; the merged asset inherits them and its
/// own acquisition cost is the sources' costs summed. Each source becomes Disposed. Posts no Journal
/// Entry -- the total booked cost is unchanged, only how it is consolidated across asset records,
/// the same "nothing posts to the GL" reasoning <c>SplitFixedAssetCommand</c> already follows.</summary>
public sealed record MergeFixedAssetsCommand(
    IReadOnlyList<Guid> SourceFixedAssetIds,
    string Code,
    string Name,
    string? SerialNumber,
    DateOnly AcquisitionDate,
    decimal ResidualValue,
    int UsefulLifeMonths,
    DateOnly DepreciationStartDate)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
