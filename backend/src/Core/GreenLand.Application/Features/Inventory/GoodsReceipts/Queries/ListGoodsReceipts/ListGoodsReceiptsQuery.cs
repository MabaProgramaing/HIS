using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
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
    : IQuery<Result<CursorPagedResult<GoodsReceiptSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:goods-receipts:read";
}
