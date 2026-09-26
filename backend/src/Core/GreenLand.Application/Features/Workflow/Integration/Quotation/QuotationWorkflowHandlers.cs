using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Inventory;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.Quotation;

/// <summary>
/// The quotation approval contract (spec §16 "Quotation Approval", §55). Approval is optional by policy, exactly
/// as for sales orders: with no published <see cref="DefinitionCode"/> definition a quotation is sent the moment
/// someone sends it; with one, sending hands it to the platform and it reaches the customer only once approved.
/// </summary>
public static class QuotationWorkflowCodes
{
    public const string DefinitionCode = "billing-quotation-approval";
    public const string SourceModule = "billing";
    public const string EntityType = "Quotation";
    public const string ProcessCode = "BILLING_QUOTATION_APPROVAL";
}

/// <summary>
/// The approval start seam, the quotation twin of <c>StartSalesOrderWorkflowHandler</c>: when a quotation is sent
/// and a published definition exists, start one platform instance for it and hold the quotation in PendingApproval
/// instead; otherwise do nothing and it stays Sent. Runs inside the sending command's transaction.
/// </summary>
public sealed class StartQuotationWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartQuotationWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<QuotationSentDomainEvent>>
{
    public async Task Handle(DomainEventNotification<QuotationSentDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == QuotationWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.QuotationId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            QuotationWorkflowCodes.DefinitionCode, QuotationWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                QuotationWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var quotation = await dbContext.Quotations.FirstOrDefaultAsync(q => q.Id == e.QuotationId, cancellationToken);
        if (quotation is null)
            return;

        // The value and the deepest discount let a definition route on them (e.g. a manager above a threshold).
        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["quotationId"] = sourceEntityId,
            ["number"] = e.Number,
            ["revision"] = e.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["customerId"] = e.CustomerId.ToString(),
            ["quotationValue"] = e.Total.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["submitterUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, QuotationWorkflowCodes.DefinitionCode,
            QuotationWorkflowCodes.SourceModule, QuotationWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.ExternalProcessReferences.Add(ExternalProcessReference.Start(
            QuotationWorkflowCodes.EntityType, quotation.Id, QuotationWorkflowCodes.ProcessCode,
            quotation.RowVersion, dateTimeProvider.UtcNow, instance.Id));

        quotation.HoldForApproval();

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Quotation workflow for {Number} failed to start: {Error}", e.Number, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>
/// Applies a terminal workflow outcome back to the quotation: approval sends it, rejection cancels it (a sent
/// quotation is revised, never edited, so a rejected one is replaced by a new revision). Idempotent through the
/// quotation's own status guards, the same stance <c>ApplySalesOrderOutcomeHandler</c> takes.
/// </summary>
public sealed class ApplyQuotationOutcomeHandler(
    IUnitOfWork unitOfWork,
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyQuotationOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != QuotationWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != QuotationWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.WorkflowInstanceId, e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(Guid workflowInstanceId, string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var quotationId))
            return;

        var quotation = await dbContext.Quotations.FirstOrDefaultAsync(q => q.Id == quotationId, cancellationToken);
        if (quotation is null)
            return;

        var reference = await dbContext.ExternalProcessReferences
            .FirstOrDefaultAsync(r => r.WorkflowInstanceId == workflowInstanceId, cancellationToken);

        try
        {
            if (approved)
                quotation.ApproveSend(dateTimeProvider.UtcNow);
            else
                quotation.Cancel(dateTimeProvider.UtcNow);

            reference?.RecordOutcome(
                approved ? ExternalProcessStatus.Approved : ExternalProcessStatus.Rejected,
                dateTimeProvider.UtcNow, reason);

            unitOfWork.Repository<GreenLand.Domain.Entities.Billing.Quotation>().Update(quotation);
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(
                "Applying the {Outcome} workflow outcome for quotation {QuotationId} was rejected by its own state machine: {Error}",
                approved ? "approved" : "rejected", quotationId, exception.Message);
        }
        catch (Exception exception)
        {
            logger.LogError(exception,
                "Applying the workflow outcome for quotation {QuotationId} failed technically; reconcile it manually.", quotationId);
        }
    }
}
