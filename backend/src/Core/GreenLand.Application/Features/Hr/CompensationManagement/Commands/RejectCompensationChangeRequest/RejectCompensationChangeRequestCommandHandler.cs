using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Common.Models;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using GreenLand.Domain.Entities.Hr;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;

public sealed class RejectCompensationChangeRequestCommandHandler(
    IUnitOfWork unitOfWork, IApplicationDbContext dbContext, IWorkflowRuntime workflowRuntime)
    : IRequestHandler<RejectCompensationChangeRequestCommand, Result>
{
    public async Task<Result> Handle(RejectCompensationChangeRequestCommand request, CancellationToken cancellationToken)
    {
        var repository = unitOfWork.Repository<CompensationChangeRequest>();
        var changeRequest = await repository.GetByIdAsync(request.Id, cancellationToken);

        if (changeRequest is null)
            return Result.Failure(Error.NotFound("CompensationChangeRequest.NotFound", $"Compensation change request '{request.Id}' was not found."));

        if (changeRequest.Status != CompensationRequestStatus.Pending)
            return Result.Failure(Error.Conflict("CompensationChangeRequest.NotPendingApproval", "This request is not awaiting approval."));

        if (await unitOfWork.Repository<Employee>().GetByIdAsync(request.ApproverId, cancellationToken) is null)
            return Result.Failure(Error.Validation("CompensationChangeRequest.InvalidApprover", "The specified approver does not exist."));

        var workflowInstanceId = await dbContext.WorkflowInstances.AsNoTracking()
            .Where(i => i.EntityType == "CompensationChangeRequest" && i.EntityId == changeRequest.Id && i.Status == WorkflowInstanceStatus.Running)
            .Select(i => (Guid?)i.Id)
            .FirstOrDefaultAsync(cancellationToken);

        if (workflowInstanceId is null)
            return Result.Failure(Error.Conflict("Workflow.NotRunning", "This request has no running workflow instance."));

        var decisionResult = await workflowRuntime.DecideAsync(
            workflowInstanceId.Value, request.ApproverId, WorkflowStepDecisionType.Rejected, request.Reason, cancellationToken);

        if (decisionResult.IsFailure)
            return Result.Failure(decisionResult.FirstError);

        if (decisionResult.Value == WorkflowDecisionOutcome.Rejected)
        {
            changeRequest.MarkRejected(request.Reason);
            repository.Update(changeRequest);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
