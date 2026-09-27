using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.Quotation;

/// <summary>
/// The quotation approval contract (spec §16, §55) between Billing and the shared workflow platform. Optional, like
/// sales-order approval: with no published definition a quotation goes to the customer the moment it is sent.
/// </summary>
public static class QuotationWorkflowCodes
{
    public const string DefinitionCode = "billing-quotation-approval";
    public const string SourceModule = "billing";
    public const string EntityType = "Quotation";
}

/// <summary>When a quotation is sent and an approval workflow is published, holds it back in PendingApproval and starts
/// one platform instance for it, inside the sending command's transaction.</summary>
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
            .FirstOrDefaultAsync(v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published, cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.QuotationId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            QuotationWorkflowCodes.DefinitionCode, QuotationWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}", QuotationWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var quotation = await dbContext.Quotations.FirstOrDefaultAsync(q => q.Id == e.QuotationId, cancellationToken);
        if (quotation is null)
            return;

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

/// <summary>Approval releases the quotation to the customer; rejection cancels it (it stays on file, and can be revised).</summary>
public sealed class ApplyQuotationOutcomeHandler(
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyQuotationOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        if (notification.DomainEvent.DefinitionCode == QuotationWorkflowCodes.DefinitionCode)
            await ApplyAsync(notification.DomainEvent.SourceEntityId, approved: true, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        if (notification.DomainEvent.DefinitionCode == QuotationWorkflowCodes.DefinitionCode)
            await ApplyAsync(notification.DomainEvent.SourceEntityId, approved: false, cancellationToken);
    }

    private async Task ApplyAsync(string sourceEntityId, bool approved, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var quotationId))
            return;

        var quotation = await dbContext.Quotations.FirstOrDefaultAsync(q => q.Id == quotationId, cancellationToken);
        if (quotation is null)
            return;

        try
        {
            if (approved)
                quotation.ReleaseApproved(dateTimeProvider.UtcNow);
            else
                quotation.Cancel(dateTimeProvider.UtcNow);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning("Quotation {QuotationId} ignored a workflow outcome its state no longer allows: {Error}", quotationId, exception.Message);
        }
    }
}
