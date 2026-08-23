using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

public sealed class CreatePurchaseOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<CreatePurchaseOrderCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(CreatePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var supplierExists = await dbContext.Suppliers.AsNoTracking()
            .AnyAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (!supplierExists)
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidSupplier", "The specified supplier does not exist."));

        var warehouseExists = await dbContext.Warehouses.AsNoTracking()
            .AnyAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (!warehouseExists)
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidWarehouse", "The specified warehouse does not exist."));

        var itemIds = request.Lines.Select(l => l.ItemId).Distinct().ToList();

        var existingItemCount = await dbContext.Items.AsNoTracking()
            .CountAsync(i => itemIds.Contains(i.Id), cancellationToken);

        if (existingItemCount != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidItem", "One or more specified items do not exist."));

        var purchaseOrder = PurchaseOrder.Create(
            id => $"PO-{dateTimeProvider.UtcNow:yyyyMMdd}-{id.ToString()[^8..].ToUpperInvariant()}",
            request.SupplierId,
            request.WarehouseId);

        foreach (var line in request.Lines)
            purchaseOrder.AddLine(line.ItemId, line.OrderedQuantity);

        await unitOfWork.Repository<PurchaseOrder>().AddAsync(purchaseOrder, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(purchaseOrder.Id);
    }
}
