using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.CreateFixedAsset;

/// <summary>Registers an asset for depreciation tracking (spec §36). Posts no Journal Entry --
/// acquisition is assumed already recorded elsewhere (a Purchase Invoice or manual entry); the
/// first real GL event is a depreciation run (see <c>RunDepreciationCommand</c>).</summary>
public sealed record CreateFixedAssetCommand(
    string Code,
    string Name,
    string? SerialNumber,
    Guid AssetAccountId,
    Guid AccumulatedDepreciationAccountId,
    Guid DepreciationExpenseAccountId,
    DateOnly AcquisitionDate,
    decimal AcquisitionCost,
    decimal ResidualValue,
    int UsefulLifeMonths,
    DateOnly DepreciationStartDate,
    GreenLand.Domain.Entities.Billing.DepreciationMethod DepreciationMethod = GreenLand.Domain.Entities.Billing.DepreciationMethod.StraightLine,
    decimal? TotalExpectedUnits = null,
    Guid? AssetCategoryId = null,
    Guid? AssetClassId = null,
    Guid? CompanyId = null)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
