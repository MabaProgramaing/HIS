using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.TransferFixedAsset;

/// <summary>Assigns (or, with a null <see cref="CostCenterId"/>, clears) which cost center this
/// asset currently belongs to (spec §37 Transfer) -- a separate command from registration, the same
/// after-the-fact-dimension pattern <c>AssignSalespersonToTerritoryCommand</c> already established.
/// Only the current location is tracked; there is no separate transfer-history ledger.</summary>
public sealed record TransferFixedAssetCommand(Guid FixedAssetId, Guid? CostCenterId) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
