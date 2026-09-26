using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.AddPurchaseOrderLine;

/// <summary>
/// Adds a new line to a purchase order that is still in Draft status. Quantity is entered either
/// directly in the item's base unit of measure or in cartons (converted via the item's
/// units-per-carton factor; fails if the item has none defined), mirroring CreatePurchaseOrder.
/// </summary>
public sealed record AddPurchaseOrderLineCommand(
    Guid PurchaseOrderId,
    Guid ItemId,
    decimal? OrderedQuantity = null,
    decimal? OrderedQuantityInCartons = null,
    decimal? BonusQuantity = null,
    decimal? UnitCost = null) : ICommand<Result<Guid>>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:purchase-orders:update";

    public string EntityName => "PurchaseOrder";

    public string? EntityId => PurchaseOrderId.ToString();

    public Guid DocumentId => PurchaseOrderId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;
}
