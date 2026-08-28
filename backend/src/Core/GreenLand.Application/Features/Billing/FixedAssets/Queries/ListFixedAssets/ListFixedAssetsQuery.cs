using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.FixedAssets.DTOs;

namespace GreenLand.Application.Features.Billing.FixedAssets.Queries.ListFixedAssets;

public sealed record ListFixedAssetsQuery : IQuery<Result<IReadOnlyList<FixedAssetDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:fixed-assets:read";
}
