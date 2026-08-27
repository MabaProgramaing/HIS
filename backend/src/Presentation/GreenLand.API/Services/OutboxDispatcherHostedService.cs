using GreenLand.Application.Common.Integration;

namespace GreenLand.API.Services;

/// <summary>
/// Polls the transactional outbox every 30 seconds and re-publishes any message left Pending/Failed
/// (spec §40.1). With the current in-process publisher this is a rarely-active safety net; it
/// becomes the primary delivery path the moment a real async transport replaces
/// <c>InProcessIntegrationEventPublisher</c>. DB-backed poll, not an in-memory queue, so unpublished
/// events survive restarts.
/// </summary>
public sealed class OutboxDispatcherHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxDispatcherHostedService> logger) : BackgroundService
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
                var dispatcher = scope.ServiceProvider.GetRequiredService<OutboxDispatcher>();
                var dispatched = await dispatcher.DispatchPendingAsync(stoppingToken);

                if (dispatched > 0)
                    logger.LogInformation("Outbox dispatcher published {Count} pending message(s).", dispatched);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Outbox dispatch tick failed.");
            }
        }
    }
}
