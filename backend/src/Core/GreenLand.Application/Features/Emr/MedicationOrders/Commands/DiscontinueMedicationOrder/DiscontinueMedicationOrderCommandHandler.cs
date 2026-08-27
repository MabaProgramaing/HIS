using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.MedicationOrders.Commands.DiscontinueMedicationOrder;

public sealed class DiscontinueMedicationOrderCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<DiscontinueMedicationOrderCommand, Result>
{
    public async Task<Result> Handle(DiscontinueMedicationOrderCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<MedicationOrder>();
        var order = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("MedicationOrder.NotFound", $"Medication order '{request.Id}' was not found."));

        try
        {
            order.Discontinue(request.Reason, request.ReasonItemId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("MedicationOrder.InvalidStatus", ex.Message));
        }

        repository.Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
