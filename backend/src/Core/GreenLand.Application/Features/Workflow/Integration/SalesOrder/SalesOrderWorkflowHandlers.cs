using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Billing.SalesOrders;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.SalesOrder;

/// <summary>
/// The sales-order approval contract (spec §16 "Sales Order Approval", §55): stable codes Billing and the
/// shared workflow platform agree on. Approval is optional by policy -- leaving the definition unpublished
/// lets orders be confirmed inline, exactly as purchase orders are approved.
/// </summary>
public static class SalesOrderWorkflowCodes
{
    public const string DefinitionCode = "billing-sales-order-approval";
    public const string SourceModule = "billing";
    public const string EntityType = "SalesOrder";
    public const string ProcessCode = "BILLING_SALES_ORDER_APPROVAL";
}

/// <summary>
/// The approval start seam, the sell-side twin of <c>StartPurchaseOrderWorkflowHandler</c>: when an order is
/// submitted and a published definition exists, start one platform instance for it and park the order in
/// PendingApproval; otherwise do nothing and let it be confirmed inline. Runs inside the submitting command's
/// transaction and records an <see cref="ExternalProcessReference"/> linking the order to the instance.
/// </summary>
public sealed class StartSalesOrderWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartSalesOrderWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<SalesOrderSubmittedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<SalesOrderSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == SalesOrderWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.SalesOrderId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            SalesOrderWorkflowCodes.DefinitionCode, SalesOrderWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                SalesOrderWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var order = await dbContext.SalesOrders.FirstOrDefaultAsync(o => o.Id == e.SalesOrderId, cancellationToken);
        if (order is null)
            return;

        // The order total lets a definition route on value (e.g. a manager above a threshold).
        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["salesOrderId"] = sourceEntityId,
            ["number"] = e.Number,
            ["customerId"] = e.CustomerId.ToString(),
            ["orderValue"] = e.Total.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["submitterUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, SalesOrderWorkflowCodes.DefinitionCode,
            SalesOrderWorkflowCodes.SourceModule, SalesOrderWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            SalesOrderWorkflowCodes.EntityType, order.Id, SalesOrderWorkflowCodes.ProcessCode,
            order.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        order.MarkPendingApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Sales order workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Applies a terminal workflow outcome back to the sales order: approval confirms it and reserves its goods,
/// exactly as an inline confirmation does -- after checking credit and the sales controls again, since the
/// customer's exposure may have grown while the order waited; if either no longer passes, the order goes back to
/// Submitted for a person to confirm (or override) where those checks apply. Rejection cancels it, and it stays
/// historically visible.
/// Idempotent through the order's own status guards. A technical failure is logged for reconciliation, not
/// rolled back -- the same stance <c>ApplyPurchaseOrderOutcomeHandler</c> takes.
/// </summary>
public sealed class ApplySalesOrderOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IInventoryConcurrencyLock concurrencyLock,
    IDocumentNumberGenerator documentNumberGenerator,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplySalesOrderOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != SalesOrderWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != SalesOrderWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var orderId))
            return;

        var order = await dbContext.SalesOrders.Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == orderId, cancellationToken);
        if (order is null)
            return;

        var reference = await dbContext.ExternalProcessReferences
            .FirstOrDefaultAsync(r => r.WorkflowInstanceId == workflowInstanceId, cancellationToken);

        try
        {
            if (approved && order.Status == GreenLand.Domain.Entities.Billing.SalesOrderStatus.PendingApproval)
            {
                var credit = await SalesOrderCredit.EnforceAsync(dbContext, currentUser, dateTimeProvider, order, overrideLimit: false, cancellationToken);
                var controls = credit.IsSuccess
                    ? await SalesOrderCredit.EnforceControlsAsync(dbContext, currentUser, dateTimeProvider, order, overrideControls: false, cancellationToken)
                    : credit;

                if (controls.IsFailure)
                {
                    logger.LogWarning(
                        "Sales order {Number} was approved but can no longer be confirmed as it stands ({Error}); it is back in Submitted.",
                        order.Number, controls.FirstError.Message);

                    order.ReturnToSubmitted();
                    reference?.RecordOutcome(ExternalProcessStatus.Approved, dateTimeProvider.UtcNow, controls.FirstError.Message);
                    unitOfWork.Repository<GreenLand.Domain.Entities.Billing.SalesOrder>().Update(order);
                    await unitOfWork.SaveChangesAsync(cancellationToken);
                    return;
                }
            }

            if (approved)
                order.Confirm(dateTimeProvider.UtcNow);
            else
                order.Cancel(dateTimeProvider.UtcNow);

            reference?.RecordOutcome(
                approved ? ExternalProcessStatus.Approved : ExternalProcessStatus.Rejected,
                dateTimeProvider.UtcNow, reason);

            unitOfWork.Repository<GreenLand.Domain.Entities.Billing.SalesOrder>().Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            if (approved)
            {
                await new SalesOrderStock(dbContext, unitOfWork, concurrencyLock, documentNumberGenerator, currentUser, dateTimeProvider)
                    .ReserveOpenQuantitiesAsync(order, cancellationToken);
            }
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for sales order {OrderId} was rejected by its own state machine: {Error}",
                approved ? "approved" : "rejected", orderId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the workflow outcome for sales order {OrderId} failed technically; reconcile it manually.", orderId);
        }
    }
}
