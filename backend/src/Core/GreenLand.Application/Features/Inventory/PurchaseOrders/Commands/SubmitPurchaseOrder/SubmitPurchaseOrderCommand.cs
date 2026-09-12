using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.SubmitPurchaseOrder;

public sealed record SubmitPurchaseOrderCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;
}
