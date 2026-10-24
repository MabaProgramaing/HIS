using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Workflow.QueueTasks;
using MediatR;

namespace GreenLand.API.Services;

/// <summary>
/// Escalates late queue tasks (nursing tasks and any other module's queue work) every minute: past due to the
/// first level, past the grace period to the second. The sweep works from what is late now, so a missed pass
/// only delays an escalation.
/// </summary>
public sealed class QueueTaskEscalationHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<QueueTaskEscalationHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = QueueTaskEscalationHeartbeatHealthCheck.Interval;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(PollInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;

                using var scope = scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<ISender>();
                var result = await sender.Send(new EscalateOverdueQueueTasksCommand(), stoppingToken);

                if (result.IsSuccess)
                    heartbeat.RecordSuccess(QueueTaskEscalationHeartbeatHealthCheck.JobName);

                if (result.IsSuccess && result.Value > 0)
                    logger.LogInformation("Escalated {Count} late queue task(s).", result.Value);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Queue task escalation sweep failed.");
            }
        }
    }
}
