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
        var decidedByUserId = (await dbContext.WorkflowApprovalDecisions.AsNoTracking()
            .Where(d => d.WorkflowInstanceId == workflowInstanceId)
            .Select(d => new { d.DecidedAt, Value = (Guid?)d.ActorId })
            .ToListAsync(cancellationToken))
            .OrderByDescending(d => d.DecidedAt)
            .Select(d => d.Value)
            .FirstOrDefault();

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
