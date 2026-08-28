using System.Globalization;
using System.Text.Json;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.DepartmentRequisition;

/// <summary>
/// Starts an approval instance when a department requisition is submitted (spec §14.2, §3.3).
/// Best-effort by design: if no published definition exists for this code, the requisition simply
/// stays Requested and is approved inline. That is the "approval optional by policy" rule — a site
/// that does not gate ward requests should not have them stuck waiting for a workflow that is not
/// configured.
/// </summary>
public sealed class StartDepartmentRequisitionWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartDepartmentRequisitionWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent>>
{
    public async Task Handle(
        DomainEventNotification<DepartmentRequisitionSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == DepartmentRequisitionWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);

        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);

        if (publishedVersion is null)
            return;

        var sourceEntityId = e.DepartmentRequisitionId.ToString();

        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            DepartmentRequisitionWorkflowCodes.DefinitionCode, DepartmentRequisitionWorkflowCodes.SourceModule,
            sourceEntityId, sourceEntityId);

        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                DepartmentRequisitionWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var requisition = await dbContext.DepartmentRequisitions
            .FirstOrDefaultAsync(r => r.Id == e.DepartmentRequisitionId, cancellationToken);

        if (requisition is null)
            return;

        var contextJson = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["departmentRequisitionId"] = sourceEntityId,
            ["number"] = e.Number,
            ["requestingWarehouseId"] = e.RequestingWarehouseId.ToString(),
            ["supplyingWarehouseId"] = e.SupplyingWarehouseId.ToString(),
            ["priority"] = e.Priority,
            ["totalRequestedQuantity"] = e.TotalRequestedQuantity.ToString(CultureInfo.InvariantCulture),
            ["requestorUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, DepartmentRequisitionWorkflowCodes.DefinitionCode,
            DepartmentRequisitionWorkflowCodes.SourceModule, DepartmentRequisitionWorkflowCodes.EntityType,
            sourceEntityId, sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);

        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            DepartmentRequisitionWorkflowCodes.EntityType, requisition.Id, DepartmentRequisitionWorkflowCodes.ProcessCode,
            requisition.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        requisition.MarkPendingExternalApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);

        if (runResult.IsFailure)
        {
            logger.LogWarning("Department requisition workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Applies a terminal workflow outcome back to the requisition (spec §4.3). Idempotent — the entity's
/// own <c>RecordApprovalOutcome</c> ignores a replayed decision, which matters because the platform
/// may legitimately redeliver.
/// </summary>
public sealed class ApplyDepartmentRequisitionOutcomeHandler(
    IApplicationDbContext dbContext,
    ILogger<ApplyDepartmentRequisitionOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return e.DefinitionCode != DepartmentRequisitionWorkflowCodes.DefinitionCode
            ? Task.CompletedTask
            : ApplyAsync(e.SourceEntityId, approved: true, cancellationToken);
    }

    public Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;

        return e.DefinitionCode != DepartmentRequisitionWorkflowCodes.DefinitionCode
            ? Task.CompletedTask
            : ApplyAsync(e.SourceEntityId, approved: false, cancellationToken);
    }

    private async Task ApplyAsync(string sourceEntityId, bool approved, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var requisitionId))
            return;

        var requisition = await dbContext.DepartmentRequisitions
            .FirstOrDefaultAsync(r => r.Id == requisitionId, cancellationToken);

        if (requisition is null)
            return;

        try
        {
            requisition.RecordApprovalOutcome(approved);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            // Logged rather than rethrown (spec §44): a stale outcome must not fail the workflow
            // transaction, it needs reconciling by hand.
            logger.LogWarning(exception,
                "Could not apply workflow outcome to department requisition {RequisitionId}.", requisitionId);
        }
    }
}
