using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.PurchaseRequisition;

/// <summary>
/// Applies a terminal workflow outcome back to the purchase requisition (spec §4.3, §6.2). Idempotent
/// — a replayed outcome does not re-transition; the requisition's own status guards enforce that. A
/// technical failure inside the apply path is logged for reconciliation, not rolled back (spec §44).
/// On approval the requisition is Approved (a buyer then sources it); on rejection it is Rejected and
/// stays historically visible.
/// </summary>
public sealed class ApplyPurchaseRequisitionOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyPurchaseRequisitionOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != PurchaseRequisitionWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != PurchaseRequisitionWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var requisitionId))
            return;

        var requisition = await dbContext.PurchaseRequisitions
            .FirstOrDefaultAsync(r => r.Id == requisitionId, cancellationToken);
        if (requisition is null)
            return;

        var reference = await dbContext.ExternalProcessReferences
            .FirstOrDefaultAsync(r => r.WorkflowInstanceId == workflowInstanceId, cancellationToken);

        try
        {
            if (approved)
                requisition.Approve(reason);
            else
                requisition.Reject(reason);

            reference?.RecordOutcome(
                approved ? ExternalProcessStatus.Approved : ExternalProcessStatus.Rejected,
                dateTimeProvider.UtcNow, reason);

            unitOfWork.Repository<GreenLand.Domain.Entities.Inventory.PurchaseRequisition>().Update(requisition);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for requisition {RequisitionId} was rejected by its own state machine: {Error}",
                approved ? "approved" : "rejected", requisitionId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the workflow outcome for requisition {RequisitionId} failed technically; reconcile it manually.", requisitionId);
        }
    }
}
