using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Workflow.Engine;

namespace GreenLand.API.Services;

/// <summary>
/// Polls the durable WorkflowTimers table every 30 seconds and fires due timers through
/// <see cref="WorkflowTimerProcessor"/>. Deliberately a DB-backed poll, not an in-memory timer:
/// pending SLA/escalation/delay work survives restarts and deployments (spec §24, SWF-NFR-002).
/// </summary>
public sealed class WorkflowTimerHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<WorkflowTimerHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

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
                var processor = scope.ServiceProvider.GetRequiredService<WorkflowTimerProcessor>();
                await processor.ProcessDueTimersAsync(stoppingToken);
                heartbeat.RecordSuccess(WorkflowTimerHeartbeatHealthCheck.JobName);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Workflow timer dispatch tick failed.");
            }
        }
    }
}
