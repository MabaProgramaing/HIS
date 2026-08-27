using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.PurchaseRequisition;

/// <summary>
/// The purchase-requisition approval start seam (spec §6.2, §3.3). When a requisition is submitted,
/// start one platform instance for it — best-effort: if no published
/// <c>inventory-purchase-requisition-approval</c> definition exists, or the requestor is not linked
/// to an app user, the event is skipped with a log line and the requisition simply waits for inline
/// approval. Runs inside the submitting command's transaction (the in-process equivalent of a
/// transactional outbox). Also records an <see cref="ExternalProcessReference"/> so the Inventory
/// document links back to the workflow instance and the stale-outcome check has the row version.
/// </summary>
public sealed class StartPurchaseRequisitionWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartPurchaseRequisitionWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<PurchaseRequisitionSubmittedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PurchaseRequisitionSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == PurchaseRequisitionWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.PurchaseRequisitionId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            PurchaseRequisitionWorkflowCodes.DefinitionCode, PurchaseRequisitionWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                PurchaseRequisitionWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var requisition = await dbContext.PurchaseRequisitions
            .FirstOrDefaultAsync(r => r.Id == e.PurchaseRequisitionId, cancellationToken);
        if (requisition is null)
            return;

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["purchaseRequisitionId"] = sourceEntityId,
            ["number"] = e.Number,
            ["facilityId"] = e.FacilityId.ToString(),
            ["departmentWarehouseId"] = e.DepartmentWarehouseId.ToString(),
            ["estimatedTotal"] = e.EstimatedTotal.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["hasControlledItem"] = e.HasControlledItem ? "true" : "false",
            ["priority"] = e.Priority,
            ["requestorUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, PurchaseRequisitionWorkflowCodes.DefinitionCode,
            PurchaseRequisitionWorkflowCodes.SourceModule, PurchaseRequisitionWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            PurchaseRequisitionWorkflowCodes.EntityType, requisition.Id, PurchaseRequisitionWorkflowCodes.ProcessCode,
            requisition.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        requisition.MarkPendingExternalApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Purchase requisition workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
