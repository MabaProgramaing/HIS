using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.ApprovePayrollRun;
using GreenLand.Application.Features.Hr.PayrollRuns.Commands.RejectPayrollRun;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrPayroll;

/// <summary>
/// The HR-payroll outcome seam, mirroring <see cref="Integration.HrLeave.ApplyLeaveWorkflowOutcomeHandler"/>
/// with one real difference: the platform instance only reaches <c>Completed</c> after BOTH sequential
/// steps (Payroll Officer, then Payroll Finalizer) individually approve -- there is no per-step domain
/// event. So this handler replays every recorded <c>WorkflowApprovalDecision</c> for the instance, in
/// order, through <see cref="ApprovePayrollRunCommandHandler"/> once each -- reproducing exactly the state
/// trajectory two separate manual HR-then-Finance approvals would have produced (Status stays
/// PendingApproval after the first replay, then reaches Finalized after the second), with a real
/// <see cref="PayrollRunApproval"/> audit row per stage. Each replay is a full, independent command
/// invocation against the *same* entity within one method call, so <see cref="IApplicationDbContext.DetachAllTracked"/>
/// runs between them -- <c>GenericRepository.GetByIdAsync</c> always reads with <c>AsNoTracking()</c>, so
/// without detaching, the second replay's own freshly-read instance collides with the first replay's
/// still-tracked, already-saved one ("already tracked" from EF's identity map) instead of cleanly applying.
/// A rejection at either stage terminates the whole platform instance immediately (the engine never
/// proceeds to Finance once HR rejects), so
/// <see cref="Handle(DomainEventNotification{WorkflowInstanceRejectedDomainEvent}, CancellationToken)"/>
/// only ever needs to apply one rejection.
/// </summary>
public sealed class ApplyPayrollWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyPayrollWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrPayrollWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var payrollRunId))
            return;

        var run = await dbContext.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == payrollRunId, cancellationToken);
        if (run is null || run.Status != PayrollRunStatus.PendingApproval)
        {
            logger.LogInformation(
                "Payroll run {PayrollRunId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                payrollRunId, run?.Status, domainEvent.WorkflowInstanceId);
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
                    "No approver employee could be resolved for payroll workflow {InstanceId} decision by user {ActorId}; " +
                    "outcome not fully applied -- reconcile payroll run {PayrollRunId} manually.",
                    domainEvent.WorkflowInstanceId, decision.ActorId, payrollRunId);
                return;
            }

            // Technical failure inside HR's apply path must not roll back the recorded decision -- logged
            // for operator reconciliation instead of failing the approver's request (spec §44/§45).
            try
            {
                var handler = new ApprovePayrollRunCommandHandler(unitOfWork, dbContext, dateTimeProvider);
                var result = await handler.Handle(
                    new ApprovePayrollRunCommand(payrollRunId, approverEmployeeId.Value, "Approved via the workflow platform."),
                    cancellationToken);

                if (result.IsFailure)
                {
                    logger.LogWarning("Applying the approved payroll workflow {InstanceId} was rejected by HR: {Error}",
                        domainEvent.WorkflowInstanceId, result.FirstError.Message);
                    return;
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Applying the approved payroll workflow {InstanceId} failed technically; reconcile payroll run {PayrollRunId} manually.",
                    domainEvent.WorkflowInstanceId, payrollRunId);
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
        if (domainEvent.DefinitionCode != HrPayrollWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var payrollRunId))
            return;

        var run = await dbContext.PayrollRuns.AsNoTracking().FirstOrDefaultAsync(r => r.Id == payrollRunId, cancellationToken);
        if (run is null || run.Status != PayrollRunStatus.PendingApproval)
        {
            logger.LogInformation(
                "Payroll run {PayrollRunId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                payrollRunId, run?.Status, domainEvent.WorkflowInstanceId);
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
                "No approver employee could be resolved for payroll workflow {InstanceId}; outcome not applied.",
                domainEvent.WorkflowInstanceId);
            return;
        }

        try
        {
            var handler = new RejectPayrollRunCommandHandler(unitOfWork, dbContext, dateTimeProvider);
            var result = await handler.Handle(
                new RejectPayrollRunCommand(payrollRunId, approverEmployeeId.Value, domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected payroll workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected payroll workflow {InstanceId} failed technically; reconcile payroll run {PayrollRunId} manually.",
                domainEvent.WorkflowInstanceId, payrollRunId);
        }
    }
}
