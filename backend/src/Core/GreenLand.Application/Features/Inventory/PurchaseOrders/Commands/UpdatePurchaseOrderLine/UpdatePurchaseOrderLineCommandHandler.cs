using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.UpdatePurchaseOrderLine;

public sealed class UpdatePurchaseOrderLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<UpdatePurchaseOrderLineCommand, Result>
{
    public async Task<Result> Handle(UpdatePurchaseOrderLineCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
        {
            return Result.Failure(
                Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));
        }

        var line = purchaseOrder.Lines.FirstOrDefault(l => l.Id == request.LineId);

        if (line is null)
            return Result.Failure(Error.NotFound("PurchaseOrder.LineNotFound", $"Line '{request.LineId}' was not found."));

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == line.ItemId)
            .Select(i => new { i.Id, i.UnitsPerCarton })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure(Error.Validation("PurchaseOrder.InvalidItem", "The specified item does not exist."));

        decimal effectiveQuantity;

        if (request.OrderedQuantityInCartons.HasValue)
        {
            if (item.UnitsPerCarton is null)
            {
                return Result.Failure(Error.Validation(
                    "PurchaseOrder.NoCartonConversion",
                    "The specified item has no units-per-carton conversion factor defined; enter the quantity in base units instead."));
            }

            effectiveQuantity = request.OrderedQuantityInCartons.Value * item.UnitsPerCarton.Value;
        }
        else
        {
            effectiveQuantity = request.OrderedQuantity!.Value;
        }

        try
        {
            purchaseOrder.UpdateLine(request.LineId, effectiveQuantity, request.BonusQuantity, request.UnitCost);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PurchaseOrder.NotDraft", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
