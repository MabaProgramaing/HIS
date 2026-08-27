using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.GoodsReceipts.DTOs;

namespace GreenLand.Application.Features.Inventory.GoodsReceipts.Queries.GetGoodsReceiptById;

public sealed record GetGoodsReceiptByIdQuery(Guid Id) : IQuery<Result<GoodsReceiptDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:goods-receipts:read";
}
