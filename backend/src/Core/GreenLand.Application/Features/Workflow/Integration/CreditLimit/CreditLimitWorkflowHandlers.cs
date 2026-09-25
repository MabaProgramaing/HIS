using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using GreenLand.Domain.Events.Billing;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.CreditLimit;

/// <summary>
/// The credit-limit approval contract (spec §13 "Require Approval", §55) between Billing and the shared workflow
/// platform. Unlike sales-order approval this is not optional once a customer is on Require Approval: without a
/// published definition a request is refused (see <c>RequestCreditApprovalCommand</c>), so it never waits on nobody.
/// </summary>
public static class CreditLimitWorkflowCodes
{
    public const string DefinitionCode = "billing-credit-limit-approval";
    public const string SourceModule = "billing";
    public const string EntityType = "CreditLimitApproval";

    public static async Task<bool> IsPublishedAsync(IApplicationDbContext dbContext, CancellationToken cancellationToken) =>
        await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .Where(d => d.Code == DefinitionCode && !d.IsArchived)
            .AnyAsync(d => dbContext.WorkflowDefinitionVersions.Any(
                v => v.WorkflowDefinitionId == d.Id && v.Status == WorkflowDefinitionVersionStatus.Published), cancellationToken);
}

/// <summary>Starts one platform instance for a credit approval request, inside the requesting command's transaction --
/// the same seam <c>StartSalesOrderWorkflowHandler</c> uses.</summary>
public sealed class StartCreditLimitWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartCreditLimitWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<CreditLimitApprovalRequestedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<CreditLimitApprovalRequestedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == CreditLimitWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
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
            CreditLimitWorkflowCodes.DefinitionCode, CreditLimitWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        if (await dbContext.PlatformWorkflowInstances.AsNoTracking().AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken))
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                CreditLimitWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var approval = await dbContext.CreditLimitApprovals.FirstOrDefaultAsync(a => a.Id == e.ApprovalId, cancellationToken);
        if (approval is null)
            return;

        // The excess lets a definition route on how far over the limit the document goes.
        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["creditLimitApprovalId"] = sourceEntityId,
            ["documentType"] = e.DocumentType.ToString(),
            ["documentId"] = e.DocumentId.ToString(),
            ["documentNumber"] = e.DocumentNumber,
            ["customerId"] = e.CustomerId.ToString(),
            ["documentAmount"] = e.DocumentAmount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["excessAmount"] = e.ExcessAmount.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["submitterUserId"] = currentUser.UserId.Value.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, CreditLimitWorkflowCodes.DefinitionCode,
            CreditLimitWorkflowCodes.SourceModule, CreditLimitWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        approval.AttachWorkflow(instance.Id);

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Credit approval workflow for {Number} failed to start: {Error}", e.DocumentNumber, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

/// <summary>Records the workflow's decision on the approval. The document itself is not pushed forward: whoever was
/// confirming or posting it does so again, and the credit check then finds the approval.</summary>
public sealed class ApplyCreditLimitOutcomeHandler(
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    ILogger<ApplyCreditLimitOutcomeHandler> logger)
    :
    INotificationHandler<DomainEventNotification<WorkflowInstanceCompletedDomainEvent>>,
    INotificationHandler<DomainEventNotification<WorkflowInstanceRejectedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<WorkflowInstanceCompletedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != CreditLimitWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.SourceEntityId, approved: true, reason: null, cancellationToken);
    }

    public async Task Handle(DomainEventNotification<WorkflowInstanceRejectedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var e = notification.DomainEvent;
        if (e.DefinitionCode != CreditLimitWorkflowCodes.DefinitionCode)
            return;

        await ApplyAsync(e.SourceEntityId, approved: false, reason: e.Reason, cancellationToken);
    }

    private async Task ApplyAsync(string sourceEntityId, bool approved, string? reason, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(sourceEntityId, out var approvalId))
            return;

        var approval = await dbContext.CreditLimitApprovals.FirstOrDefaultAsync(a => a.Id == approvalId, cancellationToken);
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
            logger.LogWarning("Credit approval {ApprovalId} ignored a repeated workflow outcome: {Error}", approvalId, exception.Message);
        }
    }
}
