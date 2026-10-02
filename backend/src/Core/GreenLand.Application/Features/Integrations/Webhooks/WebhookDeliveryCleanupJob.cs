using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Integrations.Webhooks;

/// <summary>The daily Hangfire run of <see cref="WebhookDeliveryCleaner"/> (registered in <c>Program.cs</c>).</summary>
public sealed class WebhookDeliveryCleanupJob(WebhookDeliveryCleaner cleaner, ILogger<WebhookDeliveryCleanupJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await cleaner.RunAsync(cancellationToken);

            if (result.Deleted > 0)
                logger.LogInformation("Webhook delivery cleanup: {Deleted} old record(s) removed.", result.Deleted);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed run must not take the scheduler down; the next daily run tries again.
            logger.LogError(exception, "Webhook delivery cleanup failed.");
        }
    }
}
