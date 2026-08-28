using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrPrivilege;

/// <summary>
/// The HR privilege-governance onboarding start seam, mirroring <see cref="Integration.HrRequisition.StartRequisitionApprovalWorkflowHandler"/>:
/// when a privilege request is submitted for approval, start one platform instance routed through
/// Credentialing Officer review, then the employee's own department head (via org data), then Medical
/// Director, Credentials Committee Chair, and Medical Executive Committee Chair review in turn.
/// Deliberately best-effort -- if no published definition exists, the employee has no manager on file, or
/// no active user holds a required role, the event is skipped with a log line and HR's own approve/reject
/// screens remain the path.
/// </summary>
public sealed class StartPrivilegeApprovalWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartPrivilegeApprovalWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PrivilegeRequestSubmittedForApprovalDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == HrPrivilegeWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var employee = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == domainEvent.EmployeeId)
            .Select(e => new { e.EmployeeNumber, e.CurrentManagerId })
            .FirstOrDefaultAsync(cancellationToken);
        if (employee is null)
            return;

        // Pre-flight the employee's own manager chain (the "Department Head" stage's resolver) so an
        // unroutable request degrades to HR's own screens instead of failing the submission.
        if (employee.CurrentManagerId is null)
        {
            logger.LogInformation(
                "Privilege request {PrivilegeRequestId}: employee {EmployeeId} has no manager on file; workflow not started.",
                domainEvent.PrivilegeRequestId, domainEvent.EmployeeId);
            return;
        }

        var departmentHeadLinked = await dbContext.Employees.AsNoTracking()
            .AnyAsync(e => e.Id == employee.CurrentManagerId && e.IsActive && e.AppUserId != null, cancellationToken);
        if (!departmentHeadLinked)
        {
            logger.LogInformation(
                "Privilege request {PrivilegeRequestId}: employee's manager has no linked app user; workflow not started.",
                domainEvent.PrivilegeRequestId);
            return;
        }

        var sourceEntityId = domainEvent.PrivilegeRequestId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            HrPrivilegeWorkflowCodes.DefinitionCode, HrPrivilegeWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        var alreadyStarted = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken);
        if (alreadyStarted)
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                HrPrivilegeWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["privilegeRequestId"] = sourceEntityId,
            ["employeeId"] = domainEvent.EmployeeId.ToString(),
            ["employeeNumber"] = employee.EmployeeNumber,
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, HrPrivilegeWorkflowCodes.DefinitionCode,
            HrPrivilegeWorkflowCodes.SourceModule, HrPrivilegeWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={HrPrivilegeWorkflowCodes.DefinitionCode} v{publishedVersion.VersionNumber}; source=hr/PrivilegeRequest/{sourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Privilege request workflow for {PrivilegeRequestId} failed to start: {Error}",
                domainEvent.PrivilegeRequestId, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
