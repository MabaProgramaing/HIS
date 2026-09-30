using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Features.Integrations.Webhooks;
using Microsoft.Extensions.Options;

namespace GreenLand.API.Services;

/// <summary>
/// Sends queued webhooks (spec §98). Polls the database rather than holding an in-memory queue, so deliveries
/// survive a restart and a retry that is due after the process comes back still goes out. With no signing key
/// configured it does nothing and says so once.
/// </summary>
public sealed class WebhookDeliveryHostedService(
    IServiceScopeFactory scopeFactory,
    IOptions<WebhookOptions> options,
    IWorkflowHeartbeat heartbeat,
    ILogger<WebhookDeliveryHostedService> logger) : BackgroundService
{
    // The cadence lives on the health check, so the check cannot judge this dispatcher against an interval
    // it no longer keeps.
    private static readonly TimeSpan PollInterval = WebhookDeliveryHeartbeatHealthCheck.Interval;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured)
        {
            logger.LogWarning("Webhooks are switched off: Webhooks:SigningKey is not set (32 characters or more).");
            return;
        }

        using var timer = new PeriodicTimer(PollInterval);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;

                using var scope = scopeFactory.CreateScope();
                var attempted = await scope.ServiceProvider.GetRequiredService<WebhookDispatcher>().DispatchDueAsync(stoppingToken);

                heartbeat.RecordSuccess(WebhookDeliveryHeartbeatHealthCheck.JobName);

                if (attempted > 0)
                    logger.LogInformation("Webhook dispatcher attempted {Count} delivery(ies).", attempted);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Webhook dispatch tick failed.");
            }
        }
    }
}
