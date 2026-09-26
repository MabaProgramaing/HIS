using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListAssetImpairments;

public sealed record ListAssetImpairmentsQuery(Guid FixedAssetId) : IQuery<Result<IReadOnlyList<AssetImpairmentDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:read";
}
