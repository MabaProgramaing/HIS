using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.DiscontinueClinicalOrder;

public sealed class DiscontinueClinicalOrderCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<DiscontinueClinicalOrderCommand, Result>
{
    public async Task<Result> Handle(DiscontinueClinicalOrderCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalOrder>();
        var order = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("ClinicalOrder.NotFound", $"Order '{request.Id}' was not found."));

        try
        {
            order.Discontinue(request.Reason, request.ReasonItemId);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            return Result.Failure(Error.Conflict("ClinicalOrder.InvalidStatus", ex.Message));
        }

        repository.Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
