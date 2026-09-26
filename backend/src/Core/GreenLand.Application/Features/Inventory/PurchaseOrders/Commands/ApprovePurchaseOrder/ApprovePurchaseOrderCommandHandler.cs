using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Inventory.PurchaseOrders.Commands.ApprovePurchaseOrder;

public sealed class ApprovePurchaseOrderCommandHandler(
    IApplicationDbContext dbContext,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    ICurrentUserService currentUser)
    : IRequestHandler<ApprovePurchaseOrderCommand, Result>
{
    public async Task<Result> Handle(ApprovePurchaseOrderCommand request, CancellationToken cancellationToken)
    {
        var purchaseOrder = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken);

        if (purchaseOrder is null)
            return Result.Failure(Error.NotFound("PurchaseOrder.NotFound", $"Purchase order '{request.Id}' was not found."));

        // The approver is assigned from the authenticated principal, never taken from the request: this
        // command deliberately has no approver field for a caller to disagree with (HIS-179's shape).
        if (currentUser.UserId is not { } approverUserId)
        {
            return Result.Failure(Error.Unauthorized(
                "PurchaseOrder.ApproverUnknown",
                "Approving a purchase order must be recorded against an authenticated user."));
        }

        try
        {
            purchaseOrder.Approve(approverUserId, dateTimeProvider.UtcNow);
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
