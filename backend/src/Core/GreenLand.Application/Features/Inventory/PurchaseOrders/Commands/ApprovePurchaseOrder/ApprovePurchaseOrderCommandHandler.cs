using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;

public sealed class ApprovePurchaseOrderCommandHandler(IApplicationDbContext dbContext, IUnitOfWork unitOfWork)
    : IRequestHandler<ApprovePurchaseOrderCommand, Result>
{
    public async Task<Result> Handle(ApprovePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.Id}' was not found."));

        try
        {
            purchaseOrder.Approve();
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Validation("PurchaseOrder.InvalidTransition", ex.Message));
        }

        unitOfWork.Repository<PurchaseOrder>().Update(purchaseOrder);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
