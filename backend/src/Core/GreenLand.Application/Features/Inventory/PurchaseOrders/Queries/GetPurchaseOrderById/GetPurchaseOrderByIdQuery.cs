using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.PurchaseOrders.DTOs;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Queries.GetPurchaseOrderById;

public sealed record GetPurchaseOrderByIdQuery(Guid Id) : IQuery<Result<PurchaseOrderDto>>, IRequirePermission
{
    public string PermissionCode => "inventory:purchase-orders:read";
}
