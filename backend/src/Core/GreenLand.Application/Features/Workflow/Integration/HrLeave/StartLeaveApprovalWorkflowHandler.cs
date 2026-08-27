using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrLeave;

/// <summary>
/// The HR-leave onboarding start seam (spec J.1): when HR commits a submitted leave request, start
/// one platform instance for it. Deliberately best-effort — if no published definition exists or the
/// requester's manager chain has no linked app user, the event is skipped with a log line and HR's
/// own approval screens remain the path, so enabling the platform can never block leave submission.
/// Runs inside the submitting command's transaction (the in-process equivalent of a transactional
/// outbox: the instance commits iff the leave request does).
/// </summary>
public sealed class StartLeaveApprovalWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartLeaveApprovalWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<LeaveRequestSubmittedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<LeaveRequestSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == HrLeaveWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        // Pre-flight the manager chain so an unroutable request degrades to HR's own screens
        // instead of failing the submission.
        var employee = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == domainEvent.EmployeeId)
            .Select(e => new { e.CurrentManagerId, FirstName = e.Name.FirstName, LastName = e.Name.LastName })
            .FirstOrDefaultAsync(cancellationToken);
        if (employee?.CurrentManagerId is null)
        {
            logger.LogInformation(
                "Leave request {LeaveRequestId}: no manager on employee {EmployeeId}; workflow not started.",
                domainEvent.LeaveRequestId, domainEvent.EmployeeId);
            return;
        }

        var managerLinked = await dbContext.Employees.AsNoTracking()
            .AnyAsync(e => e.Id == employee.CurrentManagerId && e.IsActive && e.AppUserId != null, cancellationToken);
        if (!managerLinked)
        {
            logger.LogInformation(
                "Leave request {LeaveRequestId}: manager of employee {EmployeeId} has no linked app user; workflow not started.",
                domainEvent.LeaveRequestId, domainEvent.EmployeeId);
            return;
        }

        var sourceEntityId = domainEvent.LeaveRequestId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            HrLeaveWorkflowCodes.DefinitionCode, HrLeaveWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        var alreadyStarted = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken);
        if (alreadyStarted)
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                HrLeaveWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["employeeId"] = domainEvent.EmployeeId.ToString(),
            ["employeeName"] = $"{employee.FirstName} {employee.LastName}",
            ["leaveRequestId"] = sourceEntityId,
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, HrLeaveWorkflowCodes.DefinitionCode,
            HrLeaveWorkflowCodes.SourceModule, HrLeaveWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={HrLeaveWorkflowCodes.DefinitionCode} v{publishedVersion.VersionNumber}; source=hr/LeaveRequest/{sourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Leave workflow for request {LeaveRequestId} failed to start: {Error}",
                domainEvent.LeaveRequestId, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
