using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.ListGoodsReceipts;

public sealed record ListGoodsReceiptsQuery(string? Search, Guid? AfterId, int PageSize = 20)
    : IQuery<Result<CursorPagedResult<GoodsReceiptSummaryDto>>>, IRequirePermission
{
    public string PermissionCode => "inventory:goods-receipts:read";
}
