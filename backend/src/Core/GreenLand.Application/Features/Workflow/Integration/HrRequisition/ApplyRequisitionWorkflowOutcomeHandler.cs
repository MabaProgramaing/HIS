using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Requisitions.Commands.ApproveRequisitionStage;
using GreenLand.Application.Features.Hr.Requisitions.Commands.RejectRequisition;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrRequisition;

/// <summary>
/// The HR-requisition outcome seam, mirroring <see cref="Integration.HrPayroll.ApplyPayrollWorkflowOutcomeHandler"/>:
/// the platform instance only reaches <c>Completed</c> after all four sequential stages (Department Manager,
/// HR Officer, Finance Approver, Executive Approver) individually approve, so this handler replays every
/// recorded <c>WorkflowApprovalDecision</c> for the instance, in order, through
/// <see cref="ApproveRequisitionStageCommandHandler"/> once each -- reproducing exactly the state trajectory
/// four separate manual stage approvals would have produced, with a real <see cref="RequisitionApproval"/>
/// audit row per stage. <see cref="IApplicationDbContext.DetachAllTracked"/> runs between replays for the
/// same reason the payroll seam needs it (see its own doc comment). A rejection at any stage terminates the
/// whole platform instance immediately, so the rejected-outcome handler only ever applies one rejection.
/// </summary>
public sealed class ApplyRequisitionWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyRequisitionWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrRequisitionWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var requisitionId))
            return;

        var requisition = await dbContext.RecruitmentRequisitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requisitionId, cancellationToken);
        if (requisition is null || requisition.Status != RequisitionStatus.PendingApproval)
        {
            logger.LogInformation(
                "Requisition {RequisitionId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                requisitionId, requisition?.Status, domainEvent.WorkflowInstanceId);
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
                    "No approver employee could be resolved for requisition workflow {InstanceId} decision by user {ActorId}; " +
                    "outcome not fully applied -- reconcile requisition {RequisitionId} manually.",
                    domainEvent.WorkflowInstanceId, decision.ActorId, requisitionId);
                return;
            }

            try
            {
                var handler = new ApproveRequisitionStageCommandHandler(unitOfWork, dbContext, dateTimeProvider);
                var result = await handler.Handle(
                    new ApproveRequisitionStageCommand(requisitionId, approverEmployeeId.Value, "Approved via the workflow platform."),
                    cancellationToken);

                if (result.IsFailure)
                {
                    logger.LogWarning("Applying the approved requisition workflow {InstanceId} was rejected by HR: {Error}",
                        domainEvent.WorkflowInstanceId, result.FirstError.Message);
                    return;
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Applying the approved requisition workflow {InstanceId} failed technically; reconcile requisition {RequisitionId} manually.",
                    domainEvent.WorkflowInstanceId, requisitionId);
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
        if (domainEvent.DefinitionCode != HrRequisitionWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var requisitionId))
            return;

        var requisition = await dbContext.RecruitmentRequisitions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == requisitionId, cancellationToken);
        if (requisition is null || requisition.Status != RequisitionStatus.PendingApproval)
        {
            logger.LogInformation(
                "Requisition {RequisitionId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                requisitionId, requisition?.Status, domainEvent.WorkflowInstanceId);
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
                "No approver employee could be resolved for requisition workflow {InstanceId}; outcome not applied.",
                domainEvent.WorkflowInstanceId);
            return;
        }

        try
        {
            var handler = new RejectRequisitionCommandHandler(unitOfWork, dbContext, dateTimeProvider);
            var result = await handler.Handle(
                new RejectRequisitionCommand(requisitionId, approverEmployeeId.Value, domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected requisition workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected requisition workflow {InstanceId} failed technically; reconcile requisition {RequisitionId} manually.",
                domainEvent.WorkflowInstanceId, requisitionId);
        }
    }
}
