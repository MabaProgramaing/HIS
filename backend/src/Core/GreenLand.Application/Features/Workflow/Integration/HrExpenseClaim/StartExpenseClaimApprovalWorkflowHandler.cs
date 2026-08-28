using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrExpenseClaim;

/// <summary>
/// The HR expense-claim onboarding start seam, mirroring <see cref="Integration.HrCompensation.StartCompensationApprovalWorkflowHandler"/>:
/// when an employee submits an expense claim, start one platform instance routed to the claimant's own
/// direct manager, then the Finance Approver role. Deliberately best-effort -- if no published definition
/// exists, the claimant has no manager on file, or no active user holds the Finance Approver role, the event
/// is skipped with a log line and HR's own approve/reject screens remain the path.
/// </summary>
public sealed class StartExpenseClaimApprovalWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartExpenseClaimApprovalWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent>>
{
    public async Task Handle(DomainEventNotification<ExpenseClaimSubmittedForApprovalDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == HrExpenseClaimWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var claim = await dbContext.ExpenseClaims.AsNoTracking()
            .Where(c => c.Id == domainEvent.ExpenseClaimId)
            .Select(c => new { c.ClaimNumber })
            .FirstOrDefaultAsync(cancellationToken);
        if (claim is null)
            return;

        // Pre-flight the claimant's own manager chain (the "Manager Review" stage's resolver) so an
        // unroutable claim degrades to HR's own screens instead of failing the submission.
        var claimant = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == domainEvent.EmployeeId)
            .Select(e => new { e.CurrentManagerId })
            .FirstOrDefaultAsync(cancellationToken);
        if (claimant?.CurrentManagerId is null)
        {
            logger.LogInformation(
                "Expense claim {ExpenseClaimId}: claimant {EmployeeId} has no manager on file; workflow not started.",
                domainEvent.ExpenseClaimId, domainEvent.EmployeeId);
            return;
        }

        var managerLinked = await dbContext.Employees.AsNoTracking()
            .AnyAsync(e => e.Id == claimant.CurrentManagerId && e.IsActive && e.AppUserId != null, cancellationToken);
        if (!managerLinked)
        {
            logger.LogInformation(
                "Expense claim {ExpenseClaimId}: claimant's manager has no linked app user; workflow not started.",
                domainEvent.ExpenseClaimId);
            return;
        }

        var sourceEntityId = domainEvent.ExpenseClaimId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            HrExpenseClaimWorkflowCodes.DefinitionCode, HrExpenseClaimWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        var alreadyStarted = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken);
        if (alreadyStarted)
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                HrExpenseClaimWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["expenseClaimId"] = sourceEntityId,
            ["claimNumber"] = claim.ClaimNumber,
            ["employeeId"] = domainEvent.EmployeeId.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, HrExpenseClaimWorkflowCodes.DefinitionCode,
            HrExpenseClaimWorkflowCodes.SourceModule, HrExpenseClaimWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={HrExpenseClaimWorkflowCodes.DefinitionCode} v{publishedVersion.VersionNumber}; source=hr/ExpenseClaim/{sourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Expense claim workflow for {ExpenseClaimId} failed to start: {Error}",
                domainEvent.ExpenseClaimId, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
