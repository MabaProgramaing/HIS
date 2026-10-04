using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.ApproveExpenseClaim;
using GreenLand.Application.Features.Hr.ExpenseClaims.Commands.RejectExpenseClaim;
using GreenLand.Domain.Entities.Hr;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrExpenseClaim;

/// <summary>
/// The HR expense-claim outcome seam, mirroring <see cref="Integration.HrPayroll.ApplyPayrollWorkflowOutcomeHandler"/>:
/// the platform instance only reaches <c>Completed</c> after both sequential stages (the claimant's manager,
/// then Finance Approver) individually approve, so this handler replays every recorded
/// <c>WorkflowApprovalDecision</c> for the instance, in order, through <see cref="ApproveExpenseClaimCommandHandler"/>
/// once each -- reproducing exactly the state trajectory two separate manual approvals would have produced,
/// with a real <see cref="ExpenseClaimApproval"/> audit row per stage. <see cref="IApplicationDbContext.DetachAllTracked"/>
/// runs between replays for the same reason the payroll/requisition/privilege seams need it. A rejection at
/// either stage terminates the whole platform instance immediately, so the rejected-outcome handler only
/// ever applies one rejection.
/// </summary>
public sealed class ApplyExpenseClaimWorkflowOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyExpenseClaimWorkflowOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;
        if (domainEvent.DefinitionCode != HrExpenseClaimWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var expenseClaimId))
            return;

        var claim = await dbContext.ExpenseClaims.AsNoTracking().FirstOrDefaultAsync(c => c.Id == expenseClaimId, cancellationToken);
        if (claim is null || claim.Status != ExpenseClaimStatus.Pending)
        {
            logger.LogInformation(
                "Expense claim {ExpenseClaimId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                expenseClaimId, claim?.Status, domainEvent.WorkflowInstanceId);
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
                    "No approver employee could be resolved for expense claim workflow {InstanceId} decision by user {ActorId}; " +
                    "outcome not fully applied -- reconcile expense claim {ExpenseClaimId} manually.",
                    domainEvent.WorkflowInstanceId, decision.ActorId, expenseClaimId);
                return;
            }

            try
            {
                var handler = new ApproveExpenseClaimCommandHandler(unitOfWork, dbContext, dateTimeProvider);
                var result = await handler.Handle(
                    new ApproveExpenseClaimCommand(expenseClaimId, approverEmployeeId.Value, "Approved via the workflow platform."),
                    cancellationToken);

                if (result.IsFailure)
                {
                    logger.LogWarning("Applying the approved expense claim workflow {InstanceId} was rejected by HR: {Error}",
                        domainEvent.WorkflowInstanceId, result.FirstError.Message);
                    return;
                }
            }
            catch (Exception exception)
            {
                logger.LogError(exception,
                    "Applying the approved expense claim workflow {InstanceId} failed technically; reconcile expense claim {ExpenseClaimId} manually.",
                    domainEvent.WorkflowInstanceId, expenseClaimId);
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
        if (domainEvent.DefinitionCode != HrExpenseClaimWorkflowCodes.DefinitionCode)
            return;

        if (!Guid.TryParse(domainEvent.SourceEntityId, out var expenseClaimId))
            return;

        var claim = await dbContext.ExpenseClaims.AsNoTracking().FirstOrDefaultAsync(c => c.Id == expenseClaimId, cancellationToken);
        if (claim is null || claim.Status != ExpenseClaimStatus.Pending)
        {
            logger.LogInformation(
                "Expense claim {ExpenseClaimId} is {Status}; workflow outcome for {InstanceId} not applied (stale).",
                expenseClaimId, claim?.Status, domainEvent.WorkflowInstanceId);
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
                "No approver employee could be resolved for expense claim workflow {InstanceId}; outcome not applied.",
                domainEvent.WorkflowInstanceId);
            return;
        }

        try
        {
            var handler = new RejectExpenseClaimCommandHandler(unitOfWork, dbContext, dateTimeProvider);
            var result = await handler.Handle(
                new RejectExpenseClaimCommand(expenseClaimId, approverEmployeeId.Value, domainEvent.Reason ?? "Rejected via the workflow platform."),
                cancellationToken);

            if (result.IsFailure)
                logger.LogWarning("Applying the rejected expense claim workflow {InstanceId} was rejected by HR: {Error}",
                    domainEvent.WorkflowInstanceId, result.FirstError.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the rejected expense claim workflow {InstanceId} failed technically; reconcile expense claim {ExpenseClaimId} manually.",
                domainEvent.WorkflowInstanceId, expenseClaimId);
        }
    }
}
