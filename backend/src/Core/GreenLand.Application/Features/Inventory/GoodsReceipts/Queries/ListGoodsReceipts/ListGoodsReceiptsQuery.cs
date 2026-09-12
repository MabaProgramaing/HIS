using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;
using GreenLand.Domain.Entities.Inventory;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;

public sealed record ListGoodsReceiptsQuery(
    string? Search,
    Guid? AfterId,
    int PageSize = 20,
    GoodsReceiptStatus? Status = null,
    Guid? PurchaseOrderId = null,
    bool? WithOpenDiscrepanciesOnly = null)
    : IQuery<Result<CursorPagedResult<GoodsReceiptSummaryDto>>>, IRequirePermission, IInventoryFacilityScopedQuery
{
    public string PermissionCode => "inventory:goods-receipts:read";

    /// <summary>Forced to the caller's facility by FacilityScopeBehavior where a restriction applies.</summary>
    public Guid? FacilityId { get; set; }
}
