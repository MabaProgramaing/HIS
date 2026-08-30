using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Workflow.Engine;

namespace GreenLand.API.Services;

/// <summary>
/// Polls the durable email-delivery queue every 30 seconds and dispatches due rows through
/// <see cref="WorkflowEmailDispatcher"/>. Separate from the timer service so a slow or failing
/// email provider never delays SLA/escalation timers (spec Appendix G circuit isolation, lite).
/// </summary>
public sealed class WorkflowEmailHostedService(
    IServiceScopeFactory scopeFactory,
    IWorkflowHeartbeat heartbeat,
    ILogger<WorkflowEmailHostedService> logger) : BackgroundService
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
                var dispatcher = scope.ServiceProvider.GetRequiredService<WorkflowEmailDispatcher>();
                await dispatcher.DispatchDueAsync(stoppingToken);
                heartbeat.RecordSuccess(WorkflowEmailHeartbeatHealthCheck.JobName);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Workflow email dispatch tick failed.");
            }
        }
    }
}
