using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ApproveCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.RejectCompensationChangeRequest;
using GreenLand.Application.Features.Hr.CompensationManagement.Commands.ReturnCompensationChangeRequestForModification;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrCompensation;

/// <summary>
/// The HR-compensation outcome seam, mirroring <see cref="Integration.HrLeave.ApplyLeaveWorkflowOutcomeHandler"/>:
/// when the platform's compensation workflow terminates, HR revalidates its own state and applies the final
/// transition through its existing Approve/Reject/Return handlers. One real difference from Leave: the engine
/// advances past both an <see cref="WorkflowDecision.Approved"/> AND a <see cref="WorkflowDecision.Returned"/>
/// human decision the same way (there is no distinct "Returned" instance status -- see
/// <c>WorkflowEngine.ApplyDecisionAsync</c>), so <see cref="WorkflowInstanceCompletedDomainEvent"/>
/// alone can't tell them apart. This handler resolves the actual last recorded <see cref="WorkflowDecision"/>
/// for the instance to pick Approve vs. Return, instead of assuming Completed always means Approved.
/// </summary>
public sealed class ApplyCompensationWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    ILogger<ApplyCompensationWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrCompensationWorkflowCodes.DefinitionCode)
            return;

        var context = await PrepareAsync(domainEvent.WorkflowInstanceId, domainEvent.SourceEntityId, cancellationToken);
        if (context is null)
            return;

        var lastDecision = await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == domainEvent.WorkflowInstanceId)
            .OrderByDescending(d => d.Id)
            .Select(d => (WorkflowDecision?)d.Decision)
            .FirstOrDefaultAsync(cancellationToken);

        try
        {
            if (lastDecision == WorkflowDecision.Returned)
            {
                var returnHandler = new ReturnCompensationChangeRequestForModificationCommandHandler(unitOfWork, dbContext);
                var returnResult = await returnHandler.Handle(
                    new ReturnCompensationChangeRequestForModificationCommand(
                        context.Value.RequestId, context.Value.ApproverEmployeeId, "Returned for modification via the workflow platform."),
                    cancellationToken);

                if (returnResult.IsFailure)
                    logger.LogWarning("Applying the returned compensation workflow {InstanceId} was rejected by HR: {Error}",
                        domainEvent.WorkflowInstanceId, returnResult.FirstError.Message);

                return;
            }

            // Technical failure inside HR's apply path must not roll back the recorded decision -- logged
            // for operator reconciliation instead of failing the approver's request (spec §44/§45).
            var approveHandler = new ApproveCompensationChangeRequestCommandHandler(unitOfWork, dbContext);
            var result = await approveHandler.Handle(
                new ApproveCompensationChangeRequestCommand(
                    context.Value.RequestId, context.Value.ApproverEmployeeId, "Approved via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the approved compensation workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the completed compensation workflow {InstanceId} failed technically; reconcile request {RequestId} manually.",
                domainEvent.WorkflowInstanceId, context.Value.RequestId);
        }
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrCompensationWorkflowCodes.DefinitionCode)
            return;

        var context = await PrepareAsync(domainEvent.WorkflowInstanceId, domainEvent.SourceEntityId, cancellationToken);
        if (context is null)
            return;

        try
        {
            var rejectHandler = new RejectCompensationChangeRequestCommandHandler(unitOfWork, dbContext);
            var result = await rejectHandler.Handle(
                new RejectCompensationChangeRequestCommand(
                    context.Value.RequestId, context.Value.ApproverEmployeeId, domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected compensation workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected compensation workflow {InstanceId} failed technically; reconcile request {RequestId} manually.",
                domainEvent.WorkflowInstanceId, context.Value.RequestId);
        }
    }

    private async Task<(Guid RequestId, Guid ApproverEmployeeId)?> PrepareAsync(
        Guid workflowInstanceId, string sourceEntityId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var requestId))
            return null;

        var changeRequest = await dbContext.CompensationChangeRequests.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (changeRequest is null)
            return null;

        if (changeRequest.Status != CompensationRequestStatus.Pending)
        {
            logger.LogInformation(
                "Compensation change request {RequestId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                requestId, changeRequest.Status, workflowInstanceId);
            return null;
        }

        // The HR record needs an approver EMPLOYEE: the deciding user's linked employee, falling back to
        // the subject employee's manager when the decider has no HR record.
        var decidingUserId = await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == workflowInstanceId)
            .OrderByDescending(d => d.Id)
            .Select(d => (Guid?)d.ActorId)
            .FirstOrDefaultAsync(cancellationToken);

        Guid? approverEmployeeId = null;
        if (decidingUserId is not null)
            approverEmployeeId = await dbContext.Employees.AsNoTracking()
                .Where(e => e.AppUserId == decidingUserId)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

        approverEmployeeId ??= await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == changeRequest.EmployeeId)
            .Select(e => e.CurrentManagerId)
            .FirstOrDefaultAsync(cancellationToken);

        if (approverEmployeeId is null)
        {
            logger.LogWarning(
                "No approver employee could be resolved for compensation workflow {InstanceId}; outcome not applied.",
                workflowInstanceId);
            return null;
        }

        return (requestId, approverEmployeeId.Value);
    }
}
