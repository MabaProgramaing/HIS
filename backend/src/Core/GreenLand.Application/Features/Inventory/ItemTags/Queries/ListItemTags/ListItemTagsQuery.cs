using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.ItemTags.DTOs;

namespace GreenLand.Application.Features.Inventory.ItemTags.Queries.ListItemTags;

public sealed record ListItemTagsQuery(bool IncludeInactive = false, string? Search = null)
    : IQuery<Result<IReadOnlyList<ItemTagDto>>>, IRequirePermission, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:item-tags:read";
}
