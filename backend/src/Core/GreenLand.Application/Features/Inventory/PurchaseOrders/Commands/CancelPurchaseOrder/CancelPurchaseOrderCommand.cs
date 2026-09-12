using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CancelPurchaseOrder;

public sealed record CancelPurchaseOrderCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase order {Id} cancelled";
}
