using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.AssetClasses.DTOs;

namespace GreenLand.Application.Features.Billing.AssetClasses.Queries.ListAssetClasses;

public sealed record ListAssetClassesQuery(bool IncludeInactive = false, Guid? AssetCategoryId = null)
    : IQuery<Result<IReadOnlyList<AssetClassDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:asset-classes:read";
}
