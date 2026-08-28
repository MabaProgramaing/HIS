using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.SubmitCompensationChangeRequest;

/// <summary>
/// Submission always succeeds -- <see cref="CompensationChangeRequest.SubmitForApproval"/> raises
/// <c>CompensationChangeRequestSubmittedDomainEvent</c>, which
/// <c>StartCompensationApprovalWorkflowHandler</c> best-effort-turns into a shared workflow platform instance
/// after this transaction commits. An unroutable request (no linked manager, etc.) degrades to HR's own
/// Approve/Reject screens instead of blocking the submit -- see the class doc on
/// <see cref="CompensationChangeRequest"/> and <c>LeaveRequest.SubmitForApproval</c> for the identical
/// principle this now follows.
/// </summary>
public sealed class SubmitCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork)
    : IRequestHandler<SubmitCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(SubmitCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.ReturnedForModification))
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotDraft", "Only a draft or returned-for-modification request can be submitted for approval."));

        changeRequest.SubmitForApproval();
        repository.Update(changeRequest);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
