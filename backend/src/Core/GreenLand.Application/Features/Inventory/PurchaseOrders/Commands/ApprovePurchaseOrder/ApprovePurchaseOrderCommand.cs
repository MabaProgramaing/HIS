using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Messaging;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.Common;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;

public sealed record ApprovePurchaseOrderCommand(Guid Id) : ICommand<Result>, IRequirePermission, IDocumentScopedCommand, IAuditableAction, IAuditSummaryProvider
{
    public string PermissionCode => "inventory:purchase-orders:write";

    public Guid DocumentId => Id;

    public ScopedDocumentKind DocumentKind => ScopedDocumentKind.PurchaseOrder;

    public string EntityName => "PurchaseOrder";

    public string? EntityId => Id.ToString();

    public string? Summary => $"Purchase order {Id} approved";

    /// <summary>The figure an auditor wants beside an approval: what was committed, to whom.</summary>
    public async Task<string?> SummarizeAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken)
    {
        var order = await dbContext.PurchaseOrders.AsNoTracking()
            .Where(p => p.Id == Id)
            .Select(p => new
            {
                p.Number,
                p.Currency,
                Lines = p.Lines.Select(l => new { l.OrderedQuantity, l.UnitCost, l.BonusQuantity }).ToList(),
                p.TaxPercent,
                p.DiscountPercent,
                SupplierName = dbContext.Suppliers.Where(s => s.Id == p.SupplierId).Select(s => s.Name).FirstOrDefault(),
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (order is null)
            return null;

        // The same arithmetic as PurchaseOrder.NetTotal (discount first, then tax), on the projection.
        var gross = order.Lines.Sum(l => l.OrderedQuantity * (l.UnitCost ?? 0m));
        var discount = Math.Round(gross * (order.DiscountPercent ?? 0m) / 100m, 4);
        var tax = Math.Round((gross - discount) * (order.TaxPercent ?? 0m) / 100m, 4);
        var net = Math.Round(gross - discount + tax, 4);

        return $"Purchase order {order.Number} approved: net total {net:0.00} {order.Currency ?? string.Empty} to {order.SupplierName ?? "unknown supplier"}, {order.Lines.Count} line(s)".TrimEnd();
    }
}
