using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Billing.FixedAssets.Commands.SellFixedAsset;

/// <summary>Sells an asset for real proceeds (spec §37 Sale -- the second disposal type, alongside
/// the existing Write-Off). Posts Dr the caller-chosen proceeds account (e.g. Cash/Bank) for
/// <see cref="SaleProceeds"/>, Dr Accumulated Depreciation (clearing whatever's built up, if any),
/// Cr the asset's own cost account for the full original cost, and a plug line on the caller-chosen
/// <see cref="GainOrLossAccountId"/> for the difference between proceeds and net book value --
/// credited if proceeds exceed net book value (a gain), debited if proceeds fall short (a loss),
/// omitted entirely if they're equal. One account serves both directions rather than two separate
/// Gain/Loss accounts, the simplest version that's still real double-entry.</summary>
public sealed record SellFixedAssetCommand(
    Guid FixedAssetId,
    Guid FiscalPeriodId,
    DateOnly DisposalDate,
    decimal SaleProceeds,
    Guid ProceedsAccountId,
    Guid GainOrLossAccountId,
    string? Description)
    : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:write";
}
