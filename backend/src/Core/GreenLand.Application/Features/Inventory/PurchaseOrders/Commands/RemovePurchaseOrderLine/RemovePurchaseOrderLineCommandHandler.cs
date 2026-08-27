using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.RemovePurchaseOrderLine;

public sealed class RemovePurchaseOrderLineCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<RemovePurchaseOrderLineCommand, Result>
{
    public async Task<Result> Handle(RemovePurchaseOrderLineCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.PurchaseOrderId, cancellationToken);

        if (purchaseOrder is null)
        {
            return Result.Failure(
                Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.PurchaseOrderId}' was not found."));
        }

        if (purchaseOrder.Lines.All(l => l.Id != request.LineId))
            return Result.Failure(Error.NotFound("PurchaseOrder.LineNotFound", $"Line '{request.LineId}' was not found."));

        try
        {
            purchaseOrder.RemoveLine(request.LineId);
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("PurchaseOrder.NotDraft", ex.Message));
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
