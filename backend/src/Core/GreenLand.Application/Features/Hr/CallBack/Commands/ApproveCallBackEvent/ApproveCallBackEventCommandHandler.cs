using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CallBack.Commands.ApproveCallBackEvent;

public sealed class ApproveCallBackEventCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<ApproveCallBackEventCommand, Result>
{
    public async Task<Result> Handle(ApproveCallBackEventCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CallBackEvent>();
        var callBackEvent = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (callBackEvent is null)
            return Result.Failure(Error.NotFound("CallBackEvent.NotFound", $"Call-back event '{request.Id}' was not found."));

        if (callBackEvent.Status != CallBackStatus.Pending)
            return Result.Failure(Error.Conflict("CallBackEvent.NotPending", "Only a pending call-back event can be approved."));

        callBackEvent.Approve();

        repository.Update(callBackEvent);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
