using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;

public sealed class RejectCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork, IDateTimeProvider dateTimeProvider)
    : IRequestHandler<RejectCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(RejectCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status != CompensationRequestStatus.Pending || changeRequest.CurrentStage is null)
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("CompensationChangeRequest.InvalidApprover", "The specified approver does not exist."));

        var stage = changeRequest.CurrentStage.Value;
        var now = dateTimeProvider.UtcNow;

        changeRequest.Reject(request.Reason);
        repository.Update(changeRequest);

        var approval = CompensationChangeRequestApproval.Create(changeRequest.Id, stage, request.ApproverId, ApprovalDecision.Rejected, request.Reason, now);
        await unitOfWork.Repository<CompensationChangeRequestApproval>().AddAsync(approval, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
