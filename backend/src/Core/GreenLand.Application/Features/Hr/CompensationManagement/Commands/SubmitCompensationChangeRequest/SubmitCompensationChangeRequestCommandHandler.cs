using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;

public sealed class SubmitCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(SubmitCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status != CompensationRequestStatus.Draft)
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotDraft", "Only a draft request can be submitted for approval."));

        changeRequest.SubmitForApproval();

        repository.Update(changeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
