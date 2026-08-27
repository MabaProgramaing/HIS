using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.InventoryAdjustment;

/// <summary>
/// Applies a terminal workflow outcome back to the Inventory adjustment (spec §4.3, §24). Idempotent
/// — a replayed outcome does not re-transition; the adjustment's own status guards enforce that. A
/// technical failure inside the apply path is logged for reconciliation, not rolled back (spec §44).
/// On approval the adjustment is Authorized (the operator then posts it); on rejection it is
/// Rejected and stays historically visible.
/// </summary>
public sealed class ApplyInventoryAdjustmentOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyInventoryAdjustmentOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != InventoryAdjustmentWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != InventoryAdjustmentWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var adjustmentId))
            return;

        var adjustment = await dbContext.InventoryAdjustments
            .FirstOrDefaultAsync(a => a.Id == adjustmentId, cancellationToken);
        if (adjustment is null)
            return;

        var reference = await dbContext.ExternalProcessReferences
            .FirstOrDefaultAsync(r => r.WorkflowInstanceId == workflowInstanceId, cancellationToken);

        try
        {
            if (approved)
                adjustment.Authorize();
            else
                adjustment.Reject(reason);

            reference?.RecordOutcome(
                approved ? ExternalProcessStatus.Approved : ExternalProcessStatus.Rejected,
                dateTimeProvider.UtcNow, reason);

            unitOfWork.Repository<GreenLand.Domain.Entities.Inventory.InventoryAdjustment>().Update(adjustment);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for adjustment {AdjustmentId} was rejected by its own state machine: {Error}",
                approved ? "approved" : "rejected", adjustmentId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the workflow outcome for adjustment {AdjustmentId} failed technically; reconcile it manually.", adjustmentId);
        }
    }
}
