using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.AddPurchaseOrderLine;

public sealed class AddPurchaseOrderLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<AddPurchaseOrderLineCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(AddPurchaseOrderLineCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
        {
            return Result.Failure<Guid>(
                Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));
        }

        var item = await dbContext.Items.AsNoTracking()
            .Where(i => i.Id == request.ItemId)
            .Select(i => new { i.Id, i.UnitsPerCarton })
            .FirstOrDefaultAsync(cancellationToken);

        if (item is null)
            return Result.Failure<Guid>(Error.Validation("PurchaseOrder.InvalidItem", "The specified item does not exist."));

        decimal effectiveQuantity;

        if (request.OrderedQuantityInCartons.HasValue)
        {
            if (item.UnitsPerCarton is null)
            {
                return Result.Failure<Guid>(Error.Validation(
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
            purchaseOrder.AddLine(request.ItemId, effectiveQuantity, request.BonusQuantity, request.UnitCost);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure<Guid>(Error.Conflict("PurchaseOrder.NotDraft", ex.Message));
        }

        // The new line reaches the change tracker only via the parent's already-tracked Lines
        // navigation, with a client-assigned (non-default) Id -- EF's graph fixup treats that as
        // Modified rather than Added unless told explicitly, so it must be marked Added here.
        var newLine = purchaseOrder.Lines.Last();
        dbContext.PurchaseOrderLines.Add(newLine);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(newLine.Id);
    }
}
