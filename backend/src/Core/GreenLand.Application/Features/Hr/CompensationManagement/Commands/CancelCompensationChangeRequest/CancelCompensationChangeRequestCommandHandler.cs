using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CancelCompensationChangeRequest;

public sealed class CancelCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<CancelCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(CancelCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.Pending))
            return Result.Failure(Error.Conflict("CompensationChangeRequest.CannotCancel", "Only a draft or pending request can be cancelled."));

        changeRequest.Cancel(request.Reason);

        repository.Update(changeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
