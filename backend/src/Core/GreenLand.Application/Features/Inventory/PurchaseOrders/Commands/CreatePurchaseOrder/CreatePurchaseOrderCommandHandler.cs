using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Inventory.SupplierContracts;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.CreatePurchaseOrder;

public sealed class CreatePurchaseOrderCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDocumentNumberGenerator documentNumberGenerator)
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

        var items = await dbContext.Items.AsNoTracking()
            .Where(i => itemIds.Contains(i.Id))
            .Select(i => new { i.Id, i.UnitsPerCarton })
            .ToDictionaryAsync(i => i.Id, cancellationToken);

        if (items.Count != itemIds.Count)
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidItem", "One or more specified items do not exist."));

        var effectiveQuantities = new List<decimal>(request.Lines.Count);

        foreach (var line in request.Lines)
        {
            if (line.OrderedQuantityInCartons.HasValue)
            {
                var unitsPerCarton = items[line.ItemId].UnitsPerCarton;

                if (unitsPerCarton is null)
                {
                    return Result.Failure<Guid>(Error.Validation(
                        "PurchaseOrder.NoCartonConversion",
                        "The specified item has no units-per-carton conversion factor defined; enter the quantity in base units instead."));
                }

                effectiveQuantities.Add(line.OrderedQuantityInCartons.Value * unitsPerCarton.Value);
            }
            else
            {
                effectiveQuantities.Add(line.OrderedQuantity!.Value);
            }
        }

        var number = await documentNumberGenerator.GenerateAsync("PO", cancellationToken);

        var purchaseOrder = PurchaseOrder.Create(
            _ => number,
            request.SupplierId,
            request.WarehouseId);

        for (var i = 0; i < request.Lines.Count; i++)
            purchaseOrder.AddLine(request.Lines[i].ItemId, effectiveQuantities[i], request.Lines[i].BonusQuantity, request.Lines[i].UnitCost);

        await unitOfWork.Repository<PurchaseOrder>().AddAsync(purchaseOrder, cancellationToken);

        // Price the lines against any contract in force and flag the departures (spec §27.3). This
        // never fails the order -- a buyer may have a good reason to pay off-contract, and the point
        // is to surface it for review, not to refuse it.
        await ContractPricingService.ApplyAsync(
            dbContext, purchaseOrder, DateOnly.FromDateTime(DateTime.UtcNow), cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(purchaseOrder.Id);
    }
}
