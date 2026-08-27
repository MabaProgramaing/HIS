using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Domain.Entities.Hr;
using MediatR;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CancelCompensationChangeRequest;

public sealed class CancelCompensationChangeRequestCommandHandler(IUnitOfWork unitOfWork, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<CancelCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(CancelCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status is not (CompensationRequestStatus.Draft or CompensationRequestStatus.Pending or CompensationRequestStatus.ReturnedForModification))
            return Result.Failure(Error.Conflict("CompensationChangeRequest.CannotCancel", "Only a draft, pending, or returned-for-modification request can be cancelled."));

        // No-op success when Draft/ReturnedForModification never had (or no longer has) a running instance --
        // see IWorkflowRuntime.CancelAsync's doc comment. Never leaves a workflow instance dangling in
        // Running once its owning request is cancelled.
        var cancelWorkflowResult = await workflowRuntime.CancelAsync("CompensationChangeRequest", changeRequest.Id, cancellationToken);

        if (cancelWorkflowResult.IsFailure)
            return cancelWorkflowResult;

        changeRequest.Cancel(request.Reason);

        repository.Update(changeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
