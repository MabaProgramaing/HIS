using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Issues.DTOs;

namespace GreenLand.Application.Features.Inventory.Issues.Queries.GetIssuesList;

public sealed record GetIssuesListQuery(
    DateOnly? FromDate,
    DateOnly? ToDate,
    Guid? WarehouseId,
    Guid? ItemId,
    Guid? DestinationWarehouseId,
    Guid? AfterId,
    int PageSize = 20,
    string? ExecutedBy = null) : IQuery<Result<CursorPagedResult<IssueLineDto>>>, IRequirePermission, IKeysetPagedQuery
{
    public string PermissionCode => "inventory:issues:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };
}
