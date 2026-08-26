using GreenLand.Application.Common.Interfaces;
using GreenLand.Application.Features.Hr.Workflows.Runtime;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Hr.Workflows.Jobs;

/// <summary>Hangfire recurring job (registered in <c>Program.cs</c>, every 15 minutes) implementing spec
/// §103's Escalation Engine automatically -- the scheduled counterpart to the admin-triggered
/// <c>EvaluateSlaBreachesCommand</c>. Both call <see cref="WorkflowEscalationNotifier.NotifyEscalatedStepsAsync"/>
/// so neither path can silently send fewer notifications than the other.</summary>
public sealed class WorkflowEscalationNotificationJob(
    IWorkflowRuntime workflowRuntime, IUnitOfWork unitOfWork, IApplicationDbContext dbContext,
    INotificationService notificationService, IDateTimeProvider dateTimeProvider, ILogger<WorkflowEscalationNotificationJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var escalated = await workflowRuntime.EvaluateSlaBreachesAsync(cancellationToken);

            if (escalated.Count == 0)
                return;

            await unitOfWork.SaveChangesAsync(cancellationToken);

            await WorkflowEscalationNotifier.NotifyEscalatedStepsAsync(
                escalated, workflowRuntime, dbContext, notificationService, dateTimeProvider, cancellationToken);

            logger.LogInformation("WorkflowEscalationNotificationJob escalated and notified about {Count} workflow step instance(s).", escalated.Count);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "WorkflowEscalationNotificationJob failed.");
        }
    }
}
