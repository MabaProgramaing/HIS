using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.ApproveAttendanceAdjustment;
using GreenLand.Application.Features.Hr.AttendanceAdjustments.Commands.RejectAttendanceAdjustment;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;

/// <summary>
/// The HR attendance-adjustment outcome seam, mirroring <see cref="Integration.HrExpenseClaim.ApplyExpenseClaimWorkflowOutcomeHandler"/>:
/// the platform instance only reaches <c>Completed</c> after both sequential stages (the requesting
/// employee's manager, then HR Officer) individually approve, so this handler replays every recorded
/// <c>WorkflowApprovalDecision</c> for the instance, in order, through <see cref="ApproveAttendanceAdjustmentCommandHandler"/>
/// once each -- reproducing exactly the state trajectory two separate manual approvals would have produced,
/// including the target <see cref="AttendanceRecord"/> overlay + Attendance Engine recalculation that
/// happens once HR's stage clears. <see cref="IApplicationDbContext.DetachAllTracked"/> runs between
/// replays for the same reason the payroll/requisition/privilege/expense-claim seams need it. A rejection at
/// either stage terminates the whole platform instance immediately, so the rejected-outcome handler only
/// ever applies one rejection.
/// </summary>
public sealed class ApplyAttendanceAdjustmentWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyAttendanceAdjustmentWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrAttendanceAdjustmentWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var requestId))
            return;

        var request = await dbContext.AttendanceAdjustmentRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (request is null || request.Status != AttendanceAdjustmentStatus.Pending)
        {
            logger.LogInformation(
                "Attendance adjustment request {RequestId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                requestId, request?.Status, domainEvent.WorkflowInstanceId);
            return;
        }

        var decisions = await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == domainEvent.WorkflowInstanceId)
            .OrderBy(d => d.Id)
            .ToListAsync(cancellationToken);

        foreach (var decision in decisions)
        {
            var approverEmployeeId = await dbContext.Employees.AsNoTracking()
                .Where(e => e.AppUserId == decision.ActorId)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (approverEmployeeId is null)
            {
                logger.LogWarning(
                    "No approver employee could be resolved for attendance adjustment workflow {InstanceId} decision by user {ActorId}; " +
                    "outcome not fully applied -- reconcile request {RequestId} manually.",
                    domainEvent.WorkflowInstanceId, decision.ActorId, requestId);
                return;
            }

            try
            {
                var handler = new ApproveAttendanceAdjustmentCommandHandler(unitOfWork, dbContext, dateTimeProvider);
                var result = await handler.Handle(
                    new ApproveAttendanceAdjustmentCommand(requestId, approverEmployeeId.Value, "Approved via the workflow platform."),
                    cancellationToken);

                if (result.IsFailure)
                {
                    logger.LogWarning("Applying the approved attendance adjustment workflow {InstanceId} was rejected by HR: {Error}",
                        domainEvent.WorkflowInstanceId, result.FirstError.Message);
                    return;
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Applying the approved attendance adjustment workflow {InstanceId} failed technically; reconcile request {RequestId} manually.",
                    domainEvent.WorkflowInstanceId, requestId);
                return;
            }
            finally
            {
                dbContext.DetachAllTracked();
            }
        }
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrAttendanceAdjustmentWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var requestId))
            return;

        var request = await dbContext.AttendanceAdjustmentRequests.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);
        if (request is null || request.Status != AttendanceAdjustmentStatus.Pending)
        {
            logger.LogInformation(
                "Attendance adjustment request {RequestId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                requestId, request?.Status, domainEvent.WorkflowInstanceId);
            return;
        }

        // Ordered by DECIDED-AT, not by Id (HIS-188). Id is a UUIDv7 whose leading 48 bits are a
        // millisecond timestamp, so ordering by it orders by creation time at millisecond resolution --
        // and two decisions recorded in the same millisecond have no defined relative order at all.
        // Harmless where the order renders a list; here it decides WHO the outcome is attributed to.
        //
        // Sorted in memory because SQLite cannot ORDER BY a DateTimeOffset (HIS-179 threw
        // NotSupportedException on exactly that). The set is one instance's decisions, so the
        // materialisation costs nothing -- the precedent is StockReservationFeature.cs:440.
        var lastDecision = (await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == domainEvent.WorkflowInstanceId)
            .ToListAsync(cancellationToken))
            .MaxBy(d => d.DecidedAt);

        var approverEmployeeId = lastDecision is null
            ? null
            : await dbContext.Employees.AsNoTracking()
                .Where(e => e.AppUserId == lastDecision.ActorId)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(cancellationToken);

        if (approverEmployeeId is null)
        {
            logger.LogWarning(
                "No approver employee could be resolved for attendance adjustment workflow {InstanceId}; outcome not applied.",
                domainEvent.WorkflowInstanceId);
            return;
        }

        try
        {
            var handler = new RejectAttendanceAdjustmentCommandHandler(unitOfWork, dbContext, dateTimeProvider);
            var result = await handler.Handle(
                new RejectAttendanceAdjustmentCommand(requestId, approverEmployeeId.Value, domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected attendance adjustment workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected attendance adjustment workflow {InstanceId} failed technically; reconcile request {RequestId} manually.",
                domainEvent.WorkflowInstanceId, requestId);
        }
    }
}
