using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.ApproveLeaveRequest;
using GreenLand.Application.Features.Hr.LeaveRequests.Commands.RejectLeaveRequest;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrLeave;

/// <summary>
/// The HR-leave outcome seam (spec §44/J.1): when the platform's leave workflow terminates, HR
/// revalidates its own state and applies the final transition through its existing approve/reject
/// handlers (balance consumption, attendance recalculation, approval history — all HR-owned).
/// The handlers are invoked directly rather than through ISender so the module transition does not
/// depend on the deciding manager holding hr:leave-requests:write; HR's own guards still run.
/// A request that already changed state is left alone with a log line — the workflow never forces
/// a domain state (BusinessRejected/Conflict outcome).
/// </summary>
public sealed class ApplyLeaveWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    INotificationService notificationService,
    ILogger<ApplyLeaveWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrLeaveWorkflowCodes.DefinitionCode)
            return;

        var context = await PrepareAsync(domainEvent.WorkflowInstanceId, domainEvent.SourceEntityId, cancellationToken);
        if (context is null)
            return;

        // Technical failure inside HR's apply path must not roll back the recorded decision
        // (spec §44 TransientFailure / §45 "workflow approved but domain command failed"):
        // it is logged for operator reconciliation instead of failing the approver's request.
        try
        {
            var handler = new ApproveLeaveRequestCommandHandler(unitOfWork, dbContext, dateTimeProvider, notificationService);
            var result = await handler.Handle(
                new ApproveLeaveRequestCommand(context.Value.LeaveRequestId, context.Value.ApproverEmployeeId,
                    "Approved via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the approved leave workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the approved leave workflow {InstanceId} failed technically; reconcile leave request {LeaveRequestId} manually.",
                domainEvent.WorkflowInstanceId, context.Value.LeaveRequestId);
        }
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrLeaveWorkflowCodes.DefinitionCode)
            return;

        var context = await PrepareAsync(domainEvent.WorkflowInstanceId, domainEvent.SourceEntityId, cancellationToken);
        if (context is null)
            return;

        try
        {
            var handler = new RejectLeaveRequestCommandHandler(unitOfWork, dbContext, dateTimeProvider, notificationService);
            var result = await handler.Handle(
                new RejectLeaveRequestCommand(context.Value.LeaveRequestId, context.Value.ApproverEmployeeId,
                    domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected leave workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected leave workflow {InstanceId} failed technically; reconcile leave request {LeaveRequestId} manually.",
                domainEvent.WorkflowInstanceId, context.Value.LeaveRequestId);
        }
    }

    private async Task<(Guid LeaveRequestId, Guid ApproverEmployeeId)?> PrepareAsync(
        Guid workflowInstanceId, string sourceEntityId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var leaveRequestId))
            return null;

        var leaveRequest = await dbContext.LeaveRequests.AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == leaveRequestId, cancellationToken);
        if (leaveRequest is null)
            return null;

        if (leaveRequest.Status != LeaveRequestStatus.Pending)
        {
            logger.LogInformation(
                "Leave request {LeaveRequestId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                leaveRequestId, leaveRequest.Status, workflowInstanceId);
            return null;
        }

        // The HR approval record needs an approver EMPLOYEE: the deciding user's linked employee,
        // falling back to the requester's manager when the decider has no HR record.
        // Ordered by DECIDED-AT, not by Id (HIS-188). Id is a UUIDv7 whose leading 48 bits are a
        // millisecond timestamp, so ordering by it is ordering by creation time at millisecond
        // resolution -- and two decisions recorded in the same millisecond have no defined relative
        // order at all. That is harmless where the order renders a list; here it decides WHO a decision
        // is attributed to, which is the defect HIS-179 and HIS-180 spent two tasks removing elsewhere.
        //
        // The sort is in memory because SQLite cannot ORDER BY a DateTimeOffset (confirmed by HIS-179,
        // which threw NotSupportedException on exactly that). The set is the decisions of one workflow
        // instance, so materialising it costs nothing -- the same trade, and the same reasoning, as
        // StockReservationFeature does for its expiry sweep.
        var decidingUserId = (await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == workflowInstanceId)
            .Select(d => new { d.DecidedAt, Value = (Guid?)d.ActorId })
            .ToListAsync(cancellationToken))
            .OrderByDescending(d => d.DecidedAt)
            .Select(d => d.Value)
            .FirstOrDefault();

        Guid? approverEmployeeId = null;
        if (decidingUserId is not null)
            approverEmployeeId = await dbContext.Employees.AsNoTracking()
                .Where(e => e.AppUserId == decidingUserId)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

        approverEmployeeId ??= await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == leaveRequest.EmployeeId)
            .Select(e => e.CurrentManagerId)
            .FirstOrDefaultAsync(cancellationToken);

        if (approverEmployeeId is null)
        {
            logger.LogWarning(
                "No approver employee could be resolved for leave workflow {InstanceId}; outcome not applied.",
                workflowInstanceId);
            return null;
        }

        return (leaveRequestId, approverEmployeeId.Value);
    }
}
