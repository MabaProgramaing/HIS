using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.InventoryAdjustment;

/// <summary>
/// The inventory-adjustment approval start seam (spec §24, §3.3). When an adjustment is proposed,
/// start one platform instance for it — best-effort: if no published <c>inventory-adjustment-approval</c>
/// definition exists, or the proposer is not linked to an app user, the event is skipped with a log
/// line and the adjustment simply waits for inline authorization. Runs inside the proposing
/// command's transaction (the in-process equivalent of a transactional outbox). Also records an
/// <see cref="ExternalProcessReference"/> so the Inventory document links back to the workflow
/// instance and the stale-outcome check has the row version.
/// </summary>
public sealed class StartInventoryAdjustmentWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartInventoryAdjustmentWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<InventoryAdjustmentProposedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<InventoryAdjustmentProposedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == InventoryAdjustmentWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.InventoryAdjustmentId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            InventoryAdjustmentWorkflowCodes.DefinitionCode, InventoryAdjustmentWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                InventoryAdjustmentWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var adjustment = await dbContext.InventoryAdjustments
            .FirstOrDefaultAsync(a => a.Id == e.InventoryAdjustmentId, cancellationToken);
        if (adjustment is null)
            return;

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["inventoryAdjustmentId"] = sourceEntityId,
            ["number"] = e.Number,
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["totalAbsoluteDifference"] = e.TotalAbsoluteDifference.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["totalValueImpact"] = e.TotalValueImpact.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["proposerUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, InventoryAdjustmentWorkflowCodes.DefinitionCode,
            InventoryAdjustmentWorkflowCodes.SourceModule, InventoryAdjustmentWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            InventoryAdjustmentWorkflowCodes.EntityType, adjustment.Id, InventoryAdjustmentWorkflowCodes.ProcessCode,
            adjustment.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        adjustment.MarkPendingExternalApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Inventory adjustment workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
