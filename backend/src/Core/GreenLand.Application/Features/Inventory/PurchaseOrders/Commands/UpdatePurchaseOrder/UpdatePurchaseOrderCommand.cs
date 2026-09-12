using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;

/// <summary>
/// Updates the header (supplier/warehouse) of a purchase order that is still in Draft status. Both
/// fields are fully mutable while the order remains a draft; once Submitted, use Cancel-and-recreate
/// instead of reopening it.
/// </summary>
public sealed record UpdatePurchaseOrderCommand(
    Guid Id, Guid SupplierId, Guid WarehouseId) : ICommand<Result>, IRequirePermission, IAuditableAction, IWarehouseScopedCommand, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:purchase-orders:update";

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public IEnumerable<Guid?> WarehouseIds => [WarehouseId];

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;
}
