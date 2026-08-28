using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrRequisition;

/// <summary>
/// The HR-requisition onboarding start seam, mirroring <see cref="Integration.HrLeave.StartLeaveApprovalWorkflowHandler"/>:
/// when HR submits a requisition for approval, start one platform instance routed the hiring manager's own
/// manager (Department Manager stage), then HR Officer, Finance Approver, and Executive Approver roles in
/// turn. Deliberately best-effort -- if no published definition exists, the hiring manager has no manager
/// on file, or no active user holds a required role, the event is skipped with a log line and HR's own
/// approve/reject screens remain the path.
/// </summary>
public sealed class StartRequisitionApprovalWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartRequisitionApprovalWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent>>
{
    public async Task Handle(DomainEventNotification<RequisitionSubmittedForApprovalDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == HrRequisitionWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var requisition = await dbContext.RecruitmentRequisitions.AsNoTracking()
            .Where(r => r.Id == domainEvent.RequisitionId)
            .Select(r => new { r.RequisitionNumber })
            .FirstOrDefaultAsync(cancellationToken);
        if (requisition is null)
            return;

        // Pre-flight the hiring manager's own manager chain (the "Department Manager" stage's resolver)
        // so an unroutable requisition degrades to HR's own screens instead of failing the submission.
        var hiringManager = await dbContext.Employees.AsNoTracking()
            .Where(e => e.Id == domainEvent.HiringManagerId)
            .Select(e => new { e.CurrentManagerId })
            .FirstOrDefaultAsync(cancellationToken);
        if (hiringManager?.CurrentManagerId is null)
        {
            logger.LogInformation(
                "Requisition {RequisitionId}: hiring manager {HiringManagerId} has no manager on file; workflow not started.",
                domainEvent.RequisitionId, domainEvent.HiringManagerId);
            return;
        }

        var departmentManagerLinked = await dbContext.Employees.AsNoTracking()
            .AnyAsync(e => e.Id == hiringManager.CurrentManagerId && e.IsActive && e.AppUserId != null, cancellationToken);
        if (!departmentManagerLinked)
        {
            logger.LogInformation(
                "Requisition {RequisitionId}: hiring manager's manager has no linked app user; workflow not started.",
                domainEvent.RequisitionId);
            return;
        }

        var sourceEntityId = domainEvent.RequisitionId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            HrRequisitionWorkflowCodes.DefinitionCode, HrRequisitionWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        var alreadyStarted = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken);
        if (alreadyStarted)
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                HrRequisitionWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["requisitionId"] = sourceEntityId,
            ["requisitionNumber"] = requisition.RequisitionNumber,
            ["hiringManagerId"] = domainEvent.HiringManagerId.ToString(),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, HrRequisitionWorkflowCodes.DefinitionCode,
            HrRequisitionWorkflowCodes.SourceModule, HrRequisitionWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={HrRequisitionWorkflowCodes.DefinitionCode} v{publishedVersion.VersionNumber}; source=hr/RecruitmentRequisition/{sourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Requisition workflow for {RequisitionId} failed to start: {Error}",
                domainEvent.RequisitionId, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
