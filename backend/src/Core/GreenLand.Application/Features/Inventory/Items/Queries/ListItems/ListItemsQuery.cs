using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.Items.DTOs;

namespace GreenLand.Application.Features.Inventory.Items.Queries.ListItems;

/// <summary>
/// <paramref name="TagIds"/>, when non-empty, filters to items carrying ANY of the selected tags
/// (OR/union semantics) -- the more forgiving default for a search filter, consistent with how
/// <see cref="Search"/> is a single loose substring match rather than a strict all-fields match.
/// </summary>
public sealed record ListItemsQuery(string? Search, Guid? AfterId, int PageSize = 20, IReadOnlyList<Guid>? TagIds = null)
    : IQuery<Result<CursorPagedResult<ItemDto>>>, IRequirePermission, IKeysetPagedQuery, IFacilityAgnosticQuery
{
    public string PermissionCode => "inventory:items:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };
}
