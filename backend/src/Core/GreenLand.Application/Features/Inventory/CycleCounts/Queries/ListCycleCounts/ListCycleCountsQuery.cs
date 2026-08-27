using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.CycleCounts.DTOs;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.CycleCounts.Queries.ListCycleCounts;

public sealed record ListCycleCountsQuery(
    Guid? WarehouseId,
    CycleCountStatus? Status,
    string? Search,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<CycleCountSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:cycle-counts:read";
}
