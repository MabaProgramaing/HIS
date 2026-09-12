using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.ItemCategories.DTOs;

namespace GreenLand.Application.Features.Inventory.ItemCategories.Queries.ListItemCategories;

public sealed record ListItemCategoriesQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<ItemCategoryDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:item-categories:read";
}
