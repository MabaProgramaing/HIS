using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Items.DTOs;

namespace GreenLand.Application.Features.Inventory.Items.Queries.ListItems;

public sealed record ListItemsQuery(string? Search, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<ItemDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:items:read";
}
