using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.WarehouseTransfers.DTOs;

namespace GreenLand.Application.Features.Inventory.WarehouseTransfers.Queries.ListWarehouseTransfers;

public sealed record ListWarehouseTransfersQuery(
    Guid? WarehouseId,
    string? Search,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<WarehouseTransferSummaryDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:transfers:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
