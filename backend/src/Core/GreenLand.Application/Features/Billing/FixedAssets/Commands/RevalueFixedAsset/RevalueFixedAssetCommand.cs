using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.RevalueFixedAsset;

/// <summary>Adjusts an asset's carrying value up or down (spec §37 Revaluation). A positive
/// <see cref="AdjustmentAmount"/> posts Dr the asset's own cost account / Cr the caller-chosen
/// Revaluation Adjustment account; a negative amount posts the reverse. One account serves both
/// directions rather than splitting Revaluation Surplus (equity) from Revaluation Loss (P&amp;L), the
/// same "simplest version that's still real" simplification <c>SellFixedAssetCommand</c>'s own
/// Gain/Loss account already uses. The asset stays Active; this doesn't dispose it.</summary>
public sealed record RevalueFixedAssetCommand(
    Guid FixedAssetId, Guid FiscalPeriodId, DateOnly RevaluationDate, decimal AdjustmentAmount, Guid RevaluationAccountId, string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
