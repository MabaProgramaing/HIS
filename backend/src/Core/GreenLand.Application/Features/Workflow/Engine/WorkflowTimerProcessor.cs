using System.Text.Json;
using GreenLand.Application.Common.Constants;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Fires due workflow timers (spec §21/§24): SLA reminders, escalations and Timer-step delays.
/// Claiming moves rows Scheduled → Dispatched under the RowVersion concurrency token, so two nodes
/// polling concurrently cannot double-fire (SWF-NFR-001/002). Invoked by the polling hosted
/// service; also callable directly (tests, admin re-drive).
/// </summary>
public sealed class WorkflowTimerProcessor(
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    WorkflowEngine engine,
    ILogger<WorkflowTimerProcessor> logger)
{
    private const int BatchSize = 50;

    private readonly WorkflowNotifier notifier = new(dbContext);

    public async Task<int> ProcessDueTimersAsync(CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        // Materialized then filtered client-side: SQLite (used by the test fixture) cannot
        // translate DateTimeOffset comparisons. The Status filter keeps the scan bounded.
        var scheduled = await dbContext.WorkflowTimers
            .Where(t => t.Status == WorkflowTimerStatus.Scheduled)
            .ToListAsync(cancellationToken);
        var due = scheduled
            .Where(t => t.DueAt <= now)
            .OrderBy(t => t.DueAt)
            .Take(BatchSize)
            .ToList();

        if (due.Count == 0)
            return 0;

        foreach (var timer in due)
            timer.MarkDispatched();

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another node claimed part of the batch; let the next tick pick up what remains.
            return 0;
        }

        var processed = 0;
        foreach (var timer in due)
        {
            try
            {
                await ProcessOneAsync(timer, cancellationToken);
                processed++;
            }
            catch (Exception exception)
            {
                // Leave the timer Dispatched — visible to operators, never silently re-fired.
                logger.LogError(exception, "Workflow timer {TimerId} ({TimerType}) failed to fire.", timer.Id, timer.TimerType);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return processed;
    }

    private async Task ProcessOneAsync(WorkflowTimer timer, CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        var instance = await dbContext.PlatformWorkflowInstances
            .FirstAsync(i => i.Id == timer.WorkflowInstanceId, cancellationToken);

        switch (timer.TimerType)
        {
            case WorkflowTimerType.SlaReminder:
            {
                var task = await dbContext.WorkflowTasks.FirstAsync(t => t.Id == timer.TaskId, cancellationToken);
                if (task.IsActionable)
                {
                    await notifier.NotifyAsync(
                        task.AssigneeId, "Task approaching its due time", task.Title,
                        WorkflowNotificationCategories.SlaReminder, instance.Id, task.Id, task.DeepLink, cancellationToken, new NotificationKeys("slaReminder"));
                    Audit(instance, WorkflowAuditEventTypes.SlaReminderSent, task.StepKey, task.Id);
                }

                timer.MarkFired(now);
                break;
            }

            case WorkflowTimerType.Escalation:
            {
                var task = await dbContext.WorkflowTasks.FirstAsync(t => t.Id == timer.TaskId, cancellationToken);
                if (task.IsActionable)
                {
                    var targets = timer.PayloadJson is null
                        ? []
                        : JsonSerializer.Deserialize<List<Guid>>(timer.PayloadJson) ?? [];

                    foreach (var targetId in targets)
                    {
                        await notifier.NotifyAsync(
                            targetId, "Task overdue — escalated to you", task.Title,
                            WorkflowNotificationCategories.Escalation, instance.Id, task.Id, task.DeepLink, cancellationToken, new NotificationKeys("escalatedToYou"));
                    }

                    await notifier.NotifyAsync(
                        task.AssigneeId, "Task overdue", task.Title,
                        WorkflowNotificationCategories.Escalation, instance.Id, task.Id, task.DeepLink, cancellationToken, new NotificationKeys("taskOverdue"));

                    Audit(instance, WorkflowAuditEventTypes.EscalationTriggered, task.StepKey, task.Id,
                        $"targets=[{string.Join(", ", targets)}]");
                }

                timer.MarkFired(now);
                break;
            }

            case WorkflowTimerType.StepDelay:
            {
                timer.MarkFired(now);

                if (!instance.IsActive)
                    break;

                var stepInstance = await dbContext.PlatformWorkflowStepInstances
                    .FirstAsync(s => s.Id == timer.StepInstanceId, cancellationToken);
                if (stepInstance.Status != WorkflowStepStatus.Active)
                    break;

                var stepsJson = await dbContext.WorkflowDefinitionVersions.AsNoTracking()
                    .Where(v => v.Id == instance.WorkflowDefinitionVersionId)
                    .Select(v => v.StepsJson)
                    .FirstAsync(cancellationToken);
                if (!WorkflowGraphParser.TryParse(stepsJson, out var graph, out var parseErrors))
                {
                    logger.LogError("Workflow instance {InstanceId} has a corrupt published graph: {Errors}",
                        instance.Id, string.Join(" ", parseErrors));
                    break;
                }

                stepInstance.Complete(now, "Timer elapsed.");
                Audit(instance, WorkflowAuditEventTypes.TimerFired, stepInstance.StepKey);

                var step = graph!.Steps[stepInstance.StepKey];
                var result = await engine.RunAsync(instance, graph, step.Next!, cancellationToken);
                if (result.IsFailure)
                    logger.LogError("Workflow instance {InstanceId} failed while resuming after a timer: {Error}",
                        instance.Id, result.FirstError.Message);
                break;
            }
        }
    }

    private void Audit(WorkflowInstance instance, string eventType, string? stepKey = null, Guid? taskId = null, string? details = null)
    {
        dbContext.WorkflowAuditEvents.Add(WorkflowAuditEvent.Create(
            instance.Id, eventType, instance.CorrelationId, dateTimeProvider.UtcNow,
            stepKey, taskId, details: details));
    }
}
