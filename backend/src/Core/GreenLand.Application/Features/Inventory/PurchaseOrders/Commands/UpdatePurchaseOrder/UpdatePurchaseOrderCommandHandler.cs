using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrder;

public sealed class UpdatePurchaseOrderCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<UpdatePurchaseOrderCommand, Result>
{
    public async Task<Result> Handle(UpdatePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.Id}' was not found."));

        var supplierExists = await dbContext.Suppliers.AsNoTracking()
            .AnyAsync(s => s.Id == request.SupplierId, cancellationToken);

        if (!supplierExists)
            return Result.Failure(Error.Validation("PurchaseOrder.InvalidSupplier", "The specified supplier does not exist."));

        var warehouseExists = await dbContext.Warehouses.AsNoTracking()
            .AnyAsync(w => w.Id == request.WarehouseId, cancellationToken);

        if (!warehouseExists)
            return Result.Failure(Error.Validation("PurchaseOrder.InvalidWarehouse", "The specified warehouse does not exist."));

        try
        {
            purchaseOrder.UpdateHeader(request.SupplierId, request.WarehouseId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PurchaseOrder.NotDraft", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
