using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrAttendanceAdjustment;

/// <summary>
/// The HR attendance-adjustment onboarding start seam, mirroring <see cref="Integration.HrExpenseClaim.StartExpenseClaimApprovalWorkflowHandler"/>:
/// when an attendance adjustment request is created (it has no separate draft/submit step -- it lands
/// Pending immediately), start one platform instance routed to the requesting employee's own direct manager,
/// then the HR Officer role. Deliberately best-effort -- if no published definition exists, the employee has
/// no manager on file, or no active user holds the HR Officer role, the event is skipped with a log line and
/// HR's own approve/reject screens remain the path.
/// </summary>
public sealed class StartAttendanceAdjustmentApprovalWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartAttendanceAdjustmentApprovalWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent>>
{
    public async Task Handle(DomainEventNotification<AttendanceAdjustmentRequestSubmittedDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == HrAttendanceAdjustmentWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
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

        // Pre-flight the employee's own manager chain (the "Manager Review" stage's resolver) so an
        // unroutable request degrades to HR's own screens instead of failing creation.
        if (employee.CurrentManagerId is null)
        {
            logger.LogInformation(
                "Attendance adjustment request {RequestId}: employee {EmployeeId} has no manager on file; workflow not started.",
                domainEvent.AttendanceAdjustmentRequestId, domainEvent.EmployeeId);
            return;
        }

        var managerLinked = await dbContext.Employees.AsNoTracking()
            .AnyAsync(e => e.Id == employee.CurrentManagerId && e.IsActive && e.AppUserId != null, cancellationToken);
        if (!managerLinked)
        {
            logger.LogInformation(
                "Attendance adjustment request {RequestId}: employee's manager has no linked app user; workflow not started.",
                domainEvent.AttendanceAdjustmentRequestId);
            return;
        }

        var sourceEntityId = domainEvent.AttendanceAdjustmentRequestId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            HrAttendanceAdjustmentWorkflowCodes.DefinitionCode, HrAttendanceAdjustmentWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        var alreadyStarted = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken);
        if (alreadyStarted)
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                HrAttendanceAdjustmentWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["attendanceAdjustmentRequestId"] = sourceEntityId,
            ["employeeId"] = domainEvent.EmployeeId.ToString(),
            ["employeeNumber"] = employee.EmployeeNumber,
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, HrAttendanceAdjustmentWorkflowCodes.DefinitionCode,
            HrAttendanceAdjustmentWorkflowCodes.SourceModule, HrAttendanceAdjustmentWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={HrAttendanceAdjustmentWorkflowCodes.DefinitionCode} v{publishedVersion.VersionNumber}; source=hr/AttendanceAdjustmentRequest/{sourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Attendance adjustment workflow for {RequestId} failed to start: {Error}",
                domainEvent.AttendanceAdjustmentRequestId, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
