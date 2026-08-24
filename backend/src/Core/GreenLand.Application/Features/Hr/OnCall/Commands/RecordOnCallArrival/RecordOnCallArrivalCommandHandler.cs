using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.OnCall.Commands.RecordOnCallArrival;

public sealed class RecordOnCallArrivalCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<RecordOnCallArrivalCommand, Result>
{
    public async Task<Result> Handle(RecordOnCallArrivalCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<OnCallActivation>();
        var activation = await repository.GetByIdAsync(request.ActivationId, cancellationToken);

        if (activation is null)
            return Result.Failure(Error.NotFound("OnCallActivation.NotFound", $"On-call activation '{request.ActivationId}' was not found."));

        activation.RecordArrival(request.ArrivalTime, request.WorkDurationMinutes, request.Allowance);

        repository.Update(activation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
