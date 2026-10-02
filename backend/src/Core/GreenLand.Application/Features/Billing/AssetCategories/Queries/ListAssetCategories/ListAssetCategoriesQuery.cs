using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.AssetCategories.DTOs;

namespace GreenLand.Application.Features.Billing.AssetCategories.Queries.ListAssetCategories;

public sealed record ListAssetCategoriesQuery(bool IncludeInactive = false) : IQuery<Result<IReadOnlyList<AssetCategoryDto>>>, IRequirePermission
{
    public string PermissionCode => "billing:asset-categories:read";
}
