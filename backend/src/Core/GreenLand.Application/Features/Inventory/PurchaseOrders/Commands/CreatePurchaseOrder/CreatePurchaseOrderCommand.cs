using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

/// <summary>
/// A line's ordered quantity is entered either directly in the item's base UOM (OrderedQuantity)
/// or in cartons (OrderedQuantityInCartons), never both -- the handler converts cartons to base
/// UOM using the item's Item.UnitsPerCarton, and rejects the line outright if a carton quantity is
/// given for an item that has no conversion factor defined (no inferring one). BonusQuantity is
/// separate, free-of-charge quantity the supplier may additionally send on top of what's ordered.
/// </summary>
public sealed record CreatePurchaseOrderLineInput(
    Guid ItemId,
    decimal? OrderedQuantity = null,
    decimal? OrderedQuantityInCartons = null,
    decimal? BonusQuantity = null,
    decimal? UnitCost = null);

public sealed record CreatePurchaseOrderCommand(
    Guid SupplierId, Guid WarehouseId, IReadOnlyList<CreatePurchaseOrderLineInput> Lines) : ICommand<Result<Guid>>, IRequirePermission, IWarehouseScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];

    public string EntityName => "PurchaseOrder";

    public string? Summary => $"Purchase order created for supplier {SupplierId}, warehouse {WarehouseId}, {Lines.Count} line(s)";
}
