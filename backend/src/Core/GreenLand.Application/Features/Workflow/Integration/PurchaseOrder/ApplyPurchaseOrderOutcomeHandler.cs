using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.PurchaseOrder;

/// <summary>
/// Applies a terminal workflow outcome back to the purchase order (spec §4.3, §6.5). Idempotent — a
/// replayed outcome does not re-transition; the order's own status guards enforce that. A technical
/// failure inside the apply path is logged for reconciliation, not rolled back (spec §44). On
/// approval the order is Approved and ready to send; on rejection it is Cancelled and stays
/// historically visible.
/// </summary>
public sealed class ApplyPurchaseOrderOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyPurchaseOrderOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != PurchaseOrderWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != PurchaseOrderWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var orderId))
            return;

        var order = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == orderId, cancellationToken);
        if (order is null)
            return;

        var reference = await dbContext.ExternalProcessReferences
            .FirstOrDefaultAsync(r => r.WorkflowInstanceId == workflowInstanceId, cancellationToken);

        // The approver on this path is whoever decided on the platform, read back from the recorded
        // decision -- the same lookup ApplyCompensationWorkflowOutcomeHandler does, ordered by Id because
        // SQLite cannot order by the DateTimeOffset. Null when the definition auto-approved with no human
        // actor, which is an honest null rather than a fabricated approver.
        var decidedByUserId = await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == workflowInstanceId)
            .OrderByDescending(d => d.Id)
            .Select(d => (Guid?)d.ActorId)
            .FirstOrDefaultAsync(cancellationToken);

        try
        {
            if (approved)
                order.Approve(decidedByUserId, dateTimeProvider.UtcNow);
            else
                order.Cancel();

            reference?.RecordOutcome(
                approved ? ExternalProcessStatus.Approved : ExternalProcessStatus.Rejected,
                dateTimeProvider.UtcNow, reason);

            unitOfWork.Repository<GreenLand.Domain.Entities.Inventory.PurchaseOrder>().Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for purchase order {OrderId} was rejected by its own state machine: {Error}",
                approved ? "approved" : "rejected", orderId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the workflow outcome for purchase order {OrderId} failed technically; reconcile it manually.", orderId);
        }
    }
}
