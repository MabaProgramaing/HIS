using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.DisposalRequest;

/// <summary>
/// Applies a terminal workflow outcome back to the disposal request (spec §21.2, §4.3). Approval
/// only authorizes the destruction — it does not perform it. Someone still has to physically destroy
/// the goods and record the evidence through <c>RecordDisposal</c>, which is what posts the ledger
/// entry. Collapsing the two would have the system claim stock was destroyed at the moment a manager
/// clicked approve.
///
/// A technical failure inside the apply path is logged for reconciliation, not rolled back (spec §44).
/// </summary>
public sealed class ApplyDisposalRequestOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyDisposalRequestOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != DisposalRequestWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != DisposalRequestWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var disposalId))
            return;

        var disposal = await dbContext.DisposalRequests
            .FirstOrDefaultAsync(d => d.Id == disposalId, cancellationToken);
        if (disposal is null)
            return;

        var reference = await dbContext.ExternalProcessReferences
            .FirstOrDefaultAsync(r => r.WorkflowInstanceId == workflowInstanceId, cancellationToken);

        try
        {
            if (approved)
                disposal.Approve(null, dateTimeProvider.UtcNow);
            else
                disposal.Reject(reason);

            reference?.RecordOutcome(
                approved ? ExternalProcessStatus.Approved : ExternalProcessStatus.Rejected,
                dateTimeProvider.UtcNow, reason);

            unitOfWork.Repository<GreenLand.Domain.Entities.Inventory.DisposalRequest>().Update(disposal);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for disposal {DisposalId} was rejected by its own state machine: {Error}",
                approved ? "approved" : "rejected", disposalId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the workflow outcome for disposal {DisposalId} failed technically; reconcile it manually.", disposalId);
        }
    }
}
