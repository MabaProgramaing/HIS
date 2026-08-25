using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

public sealed record CreatePurchaseOrderLineInput(Guid ItemId, decimal OrderedQuantity);

public sealed record CreatePurchaseOrderCommand(
    Guid SupplierId, Guid WarehouseId, IReadOnlyList<CreatePurchaseOrderLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission
{
    public string PermissionCode => "inventory:purchase-orders:write";
}
