using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Events;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Workflow.Engine;
using GreenLand.Domain.Entities.Workflow;
using GreenLand.Domain.Events;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Integration.HrPayroll;

/// <summary>
/// The HR-payroll onboarding start seam, mirroring <see cref="Integration.HrLeave.StartLeaveApprovalWorkflowHandler"/>:
/// when HR submits a payroll run for approval, start one platform instance routed Payroll Officer role, then
/// Payroll Finalizer role. Deliberately best-effort -- if no published definition exists, or no active user
/// holds the required role (see <see cref="HrPayrollWorkflowCodes.HrReviewerRole"/>'s doc comment), the
/// event is skipped with a log line and HR's own approve/reject screens remain the path, so enabling the
/// platform can never block payroll processing.
/// </summary>
public sealed class StartPayrollApprovalWorkflowHandler(
    IApplicationDbContext dbContext,
    ICurrentUserService currentUser,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<StartPayrollApprovalWorkflowHandler> logger)
    : INotificationHandler<DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent>>
{
    public async Task Handle(DomainEventNotification<PayrollRunSubmittedForApprovalDomainEvent> notification, CancellationToken cancellationToken)
    {
        var domainEvent = notification.DomainEvent;

        if (currentUser.UserId is null)
            return;

        var definition = await dbContext.PlatformWorkflowDefinitions.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Code == HrPayrollWorkflowCodes.DefinitionCode && !d.IsArchived, cancellationToken);
        if (definition is null)
            return;

        var publishedVersion = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.WorkflowDefinitionId == definition.Id && v.Status == WorkflowDefinitionVersionStatus.Published,
                cancellationToken);
        if (publishedVersion is null)
            return;

        var run = await dbContext.PayrollRuns.AsNoTracking()
            .Where(r => r.Id == domainEvent.PayrollRunId)
            .Select(r => new { r.PayrollRunNumber, r.PayPeriodStart, r.PayPeriodEnd })
            .FirstOrDefaultAsync(cancellationToken);
        if (run is null)
            return;

        var sourceEntityId = domainEvent.PayrollRunId.ToString();
        var activeBusinessKey = WorkflowInstance.BuildActiveBusinessKey(
            HrPayrollWorkflowCodes.DefinitionCode, HrPayrollWorkflowCodes.SourceModule, sourceEntityId, sourceEntityId);
        var alreadyStarted = await dbContext.PlatformWorkflowInstances.AsNoTracking()
            .AnyAsync(i => i.ActiveBusinessKey == activeBusinessKey, cancellationToken);
        if (alreadyStarted)
            return;

        if (!WorkflowGraphParser.TryParse(publishedVersion.StepsJson, out var graph, out var parseErrors))
        {
            logger.LogError("The published {Code} graph failed to parse: {Errors}",
                HrPayrollWorkflowCodes.DefinitionCode, string.Join(" ", parseErrors));
            return;
        }

        var contextJson = System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["payrollRunId"] = sourceEntityId,
            ["payrollRunNumber"] = run.PayrollRunNumber,
            ["payPeriodStart"] = run.PayPeriodStart.ToString("yyyy-MM-dd"),
            ["payPeriodEnd"] = run.PayPeriodEnd.ToString("yyyy-MM-dd"),
        });

        var instance = WorkflowInstance.Create(
            definition.Id, publishedVersion.Id, HrPayrollWorkflowCodes.DefinitionCode,
            HrPayrollWorkflowCodes.SourceModule, HrPayrollWorkflowCodes.EntityType, sourceEntityId,
            sourceEntityId, contextJson, currentUser.UserId.Value, dateTimeProvider.UtcNow);
        dbContext.PlatformWorkflowInstances.Add(instance);

        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, WorkflowAuditEventTypes.WorkflowStarted, instance.CorrelationId, dateTimeProvider.UtcNow,
            actorId: currentUser.UserId,
            details: $"definition={HrPayrollWorkflowCodes.DefinitionCode} v{publishedVersion.VersionNumber}; source=hr/PayrollRun/{sourceEntityId}"));

        var runResult = await engine.RunAsync(instance, graph!, graph!.Start, cancellationToken);
        if (runResult.IsFailure)
        {
            logger.LogWarning("Payroll workflow for run {PayrollRunId} failed to start: {Error}",
                domainEvent.PayrollRunId, runResult.FirstError.Message);
            return;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
