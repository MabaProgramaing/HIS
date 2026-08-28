using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events.Inventory;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.PurchaseOrder;

/// <summary>
/// The purchase-order approval start seam (spec §6.5, §3.3). When an order is submitted, start one
/// platform instance for it — best-effort: with no published
/// <c>inventory-purchase-order-approval</c> definition the order simply waits for inline approval,
/// which is the intended behaviour when policy does not require a workflow for purchase orders.
/// Runs inside the submitting command's transaction and records an
/// <see cref="ExternalProcessReference"/> so the order links back to the workflow instance.
/// </summary>
public sealed class StartPurchaseOrderWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartPurchaseOrderWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<PurchaseOrderSubmittedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PurchaseOrderSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == PurchaseOrderWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.PurchaseOrderId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            PurchaseOrderWorkflowCodes.DefinitionCode, PurchaseOrderWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                PurchaseOrderWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var order = await dbContext.PurchaseOrders
            .Include(p => p.Lines)
            .FirstOrDefaultAsync(p => p.Id == e.PurchaseOrderId, cancellationToken);
        if (order is null)
            return;

        var orderValue = order.Lines.Sum(l => (l.UnitCost ?? 0m) * l.OrderedQuantity);

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["purchaseOrderId"] = sourceEntityId,
            ["number"] = e.Number,
            ["supplierId"] = e.SupplierId.ToString(),
            ["warehouseId"] = e.WarehouseId.ToString(),
            ["orderValue"] = orderValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["currency"] = order.Currency ?? string.Empty,
            ["submitterUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, PurchaseOrderWorkflowCodes.DefinitionCode,
            PurchaseOrderWorkflowCodes.SourceModule, PurchaseOrderWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            PurchaseOrderWorkflowCodes.EntityType, order.Id, PurchaseOrderWorkflowCodes.ProcessCode,
            order.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        order.MarkPendingExternalApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Purchase order workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
