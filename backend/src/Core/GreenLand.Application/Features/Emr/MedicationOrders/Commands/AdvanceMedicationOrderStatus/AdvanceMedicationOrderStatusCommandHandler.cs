using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.AdvanceMedicationOrderStatus;

public sealed class AdvanceMedicationOrderStatusCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<AdvanceMedicationOrderStatusCommand, Result>
{
    public async Task<Result> Handle(AdvanceMedicationOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<MedicationOrder>();
        var order = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("MedicationOrder.NotFound", $"Medication order '{request.Id}' was not found."));

        try
        {
            switch (request.TargetStatus)
            {
                case MedicationOrderStatus.OnHold:
                    order.Hold();
                    break;
                case MedicationOrderStatus.Active:
                    order.Resume();
                    break;
                case MedicationOrderStatus.Completed:
                    order.Complete();
                    break;
                default:
                    return Result.Failure(Error.Validation("MedicationOrder.InvalidTargetStatus", $"'{request.TargetStatus}' is not a valid target for this action."));
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("MedicationOrder.InvalidStatus", ex.Message));
        }

        repository.Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
