using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Workflow.Instances.Commands.CancelWorkflowInstance;
using GreenLand.Application.Features.Workflow.Integration.HrCompensation;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.CancelCompensationChangeRequest;

/// <summary>Cancelling the HR request also cancels its platform instance (if one is active), the same
/// "never leave a workflow instance dangling once its owning request is cancelled" guarantee
/// <c>IWorkflowRuntime.CancelAsync</c> used to provide. <see cref="CancelWorkflowInstanceCommandHandler"/> is
/// invoked directly rather than through ISender for the same reason
/// <c>ApplyLeaveWorkflowOutcomeHandler</c> does: this cancellation must not depend on the acting HR/manager
/// user holding the workflow-admin-scoped <c>workflow:instances:cancel</c> permission.</summary>
public sealed class CancelCompensationChangeRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, ICurrentUserService currentUser, IDateTimeProvider dateTimeProvider)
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

        var activeInstanceId = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .Where(i => i.DefinitionCode == HrCompensationWorkflowCodes.DefinitionCode
                && i.SourceEntityId == changeRequest.Id.ToString()
                && (i.Status == GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Running
                    || i.Status == GreenLand.Domain.Entities.Workflow.WorkflowInstanceStatus.Waiting))
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeInstanceId is not null)
        {
            var cancelHandler = new CancelWorkflowInstanceCommandHandler(unitOfWork, dbContext, currentUser, dateTimeProvider);
            var cancelResult = await cancelHandler.Handle(
                new CancelWorkflowInstanceCommand(activeInstanceId.Value, request.Reason ?? "The compensation change request was cancelled."),
                cancellationToken);

            if (cancelResult.IsFailure)
                return cancelResult;
        }

        changeRequest.Cancel(request.Reason);

        repository.Update(changeRequest);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
