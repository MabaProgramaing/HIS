using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.DisposalRequest;

/// <summary>
/// The disposal approval start seam (spec §21.2, §3.3). When a disposal is submitted, start one
/// platform instance for it — best-effort: if no published <c>inventory-disposal-approval</c>
/// definition exists, the request simply waits for inline approval by a user holding
/// <c>inventory:disposals:approve</c>. Runs inside the submitting command's transaction.
///
/// The estimated value goes into the workflow context because that is what an approval threshold is
/// normally set against: writing off a box of expired gauze and writing off a failed cold chain are
/// not decisions for the same signature.
/// </summary>
public sealed class StartDisposalRequestWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartDisposalRequestWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<DisposalRequestedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<DisposalRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == DisposalRequestWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.DisposalRequestId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            DisposalRequestWorkflowCodes.DefinitionCode, DisposalRequestWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                DisposalRequestWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var disposal = await dbContext.DisposalRequests
            .FirstOrDefaultAsync(d => d.Id == e.DisposalRequestId, cancellationToken);
        if (disposal is null)
            return;

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["disposalRequestId"] = sourceEntityId,
            ["number"] = e.Number,
            ["itemId"] = e.ItemId.ToString(),
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["quantity"] = e.Quantity.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["reason"] = e.Reason,
            ["method"] = e.Method,
            ["estimatedValue"] = (e.EstimatedValue ?? 0m).ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["requesterUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, DisposalRequestWorkflowCodes.DefinitionCode,
            DisposalRequestWorkflowCodes.SourceModule, DisposalRequestWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            DisposalRequestWorkflowCodes.EntityType, disposal.Id, DisposalRequestWorkflowCodes.ProcessCode,
            disposal.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        disposal.MarkPendingExternalApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Disposal workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
