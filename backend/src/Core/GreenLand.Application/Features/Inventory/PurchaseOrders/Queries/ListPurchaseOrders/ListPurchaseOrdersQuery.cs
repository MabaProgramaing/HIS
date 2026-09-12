using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.ListPurchaseOrders;

public sealed record ListPurchaseOrdersQuery(
    PurchaseOrderStatus? Status,
    Guid? SupplierId,
    Guid? WarehouseId,
    string? Search,
    Guid? AfterId,
    int PageSize = 20) : IQuery<Result<CursorPagedResult<PurchaseOrderSummaryDto>>>, IRequirePermission, IKeysetPagedQuery, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:purchase-orders:read";

    public object WithPage(Guid? afterId, int pageSize) => this with { AfterId = afterId, PageSize = pageSize };

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
