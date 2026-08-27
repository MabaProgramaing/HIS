using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Emr;
using MediatR;

namespace GreenLand.Application.Features.Emr.ClinicalOrders.Commands.AdvanceClinicalOrderStatus;

public sealed class AdvanceClinicalOrderStatusCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<AdvanceClinicalOrderStatusCommand, Result>
{
    public async Task<Result> Handle(AdvanceClinicalOrderStatusCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<ClinicalOrder>();
        var order = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (order is null)
            return Result.Failure(Error.NotFound("ClinicalOrder.NotFound", $"Order '{request.Id}' was not found."));

        try
        {
            switch (request.TargetStatus)
            {
                case OrderStatus.Accepted:
                    order.Accept();
                    break;
                case OrderStatus.Scheduled:
                    order.Schedule();
                    break;
                case OrderStatus.InProgress:
                    order.StartProgress();
                    break;
                case OrderStatus.Completed:
                    order.Complete();
                    break;
                case OrderStatus.Resulted:
                    order.MarkResulted();
                    break;
                default:
                    return Result.Failure(Error.Validation("ClinicalOrder.InvalidTargetStatus", $"'{request.TargetStatus}' is not a valid forward-transition target."));
            }
        }
        catch (InvalidOperationException ex)
        {
            return Result.Failure(Error.Conflict("ClinicalOrder.InvalidStatus", ex.Message));
        }

        repository.Update(order);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
