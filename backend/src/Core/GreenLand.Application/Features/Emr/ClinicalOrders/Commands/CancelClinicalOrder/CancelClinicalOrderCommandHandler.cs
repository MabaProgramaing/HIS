using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Billing.PatientBilling;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.CancelClinicalOrder;

public sealed class CancelClinicalOrderCommandHandler(IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IDateTimeProvider clock)
    : IRequestHandler<CancelClinicalOrderCommand, Result>
{
    public async Task<Result> Handle(CancelClinicalOrderCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalOrder>();
        var order = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("ClinicalOrder.NotFound", $"Order '{request.Id}' was not found."));

        try
        {
            order.Cancel(request.Reason, request.ReasonItemId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("ClinicalOrder.InvalidStatus", ex.Message));
        }

        repository.Update(order);

        // Not done, not owed: the order's pending charge goes with it.
        await VisitCharges.VoidForCancelledOrderAsync(dbContext, unitOfWork, order.Id, clock.UtcNow, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
