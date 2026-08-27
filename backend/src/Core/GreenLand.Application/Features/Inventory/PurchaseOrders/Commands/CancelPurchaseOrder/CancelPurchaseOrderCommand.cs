using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;

public sealed record CancelPurchaseOrderCommand(Guid Id) : ICommand<Result>, IRequirePermission
{
    public string PermissionCode => "inventory:purchase-orders:write";
}
