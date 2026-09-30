using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.RemovePurchaseOrderLine;

/// <summary>Removes a line from a purchase order that is still in Draft status.</summary>
public sealed record RemovePurchaseOrderLineCommand(
    Guid PurchaseOrderId, Guid LineId) : ICommand<Result>, IRequirePermission, IAuditableAction, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:purchase-orders:update";

    public string EntityName => "PurchaseOrder";

    public string? EntityId => PurchaseOrderId.ToString();

    public Guid DocumentId => PurchaseOrderId;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;
}
