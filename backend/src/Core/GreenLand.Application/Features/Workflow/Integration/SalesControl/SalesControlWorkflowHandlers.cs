using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.SalesControl;

/// <summary>
/// The sales-control approval contract (spec §124-125 "Require Manager Approval", §55) between Billing and the shared
/// workflow platform. Like credit approval it is not optional once the controls require approval: without a published
/// definition a request is refused (see <c>RequestSalesControlApprovalCommand</c>), so it never waits on nobody.
/// </summary>
public static class SalesControlWorkflowCodes
{
    public const string DefinitionCode = "billing-sales-control-approval";
    public const string SourceModule = "billing";
    public const string EntityType = "SalesControlApproval";

    public static async Task<bool> IsPublishedAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .Where(d => d.Code == DefinitionCode && !d.IsArchived)
            .AnyAsync(d => dbContext.WorkflowDefinitionVersions.Any(
                v => v.WorkflowDefinitionId == d.Id && v.Status == WorkflowDefinitionVersionStatus.Published), cancellationToken);
}

/// <summary>Starts one platform instance for a sales-control approval request, inside the requesting command's
/// transaction -- the same seam the credit-limit approval uses.</summary>
public sealed class StartSalesControlWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartSalesControlWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<SalesControlApprovalRequestedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<SalesControlApprovalRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == SalesControlWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var sourceEntityId = e.ApprovalId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            SalesControlWorkflowCodes.DefinitionCode, SalesControlWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                SalesControlWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var approval = await dbContext.SalesControlApprovals.FirstOrDefaultAsync(a => a.Id == e.ApprovalId, cancellationToken);
        if (approval is null)
            return;

        // The breaches travel with the instance so an approver sees what they are signing off.
        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["salesControlApprovalId"] = sourceEntityId,
            ["documentType"] = e.DocumentType.ToString(),
            ["documentId"] = e.DocumentId.ToString(),
            ["documentNumber"] = e.DocumentNumber,
            ["customerId"] = e.CustomerId.ToString(),
            ["documentAmount"] = e.DocumentAmount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["breaches"] = e.Breaches,
            ["submitterUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, SalesControlWorkflowCodes.DefinitionCode,
            SalesControlWorkflowCodes.SourceModule, SalesControlWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        approval.AttachWorkflow(instance.Id);

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Sales control approval workflow for {Number} failed to start: {Error}", e.DocumentNumber, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Records the workflow's decision on the approval. The document itself is not pushed forward: whoever was
/// confirming or posting it does so again, and the sales-control check then finds the approval.</summary>
public sealed class ApplySalesControlOutcomeHandler(
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplySalesControlOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != SalesControlWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != SalesControlWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var approvalId))
            return;

        var approval = await dbContext.SalesControlApprovals.FirstOrDefaultAsync(a => a.Id == approvalId, cancellationToken);
        if (approval is null)
            return;

        try
        {
            if (approved)
                approval.Approve(dateTimeProvider.UtcNow, reason);
            else
                approval.Reject(dateTimeProvider.UtcNow, reason);

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning("Sales control approval {ApprovalId} ignored a repeated workflow outcome: {Error}", approvalId, exception.Message);
        }
    }
}
