using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Billing.Notifications;

/// <summary>The daily Hangfire run of the Billing notification engine (registered in <c>Program.cs</c>).</summary>
public sealed class BillingNotificationJob(BillingNotificationDispatcher dispatcher, ILogger<BillingNotificationJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        try
        {
            var result = await dispatcher.RunAsync(cancellationToken);

            if (result.Created > 0)
            {
                logger.LogInformation(
                    "Billing notifications: {Created} created for {Users} user(s) -- {Delivered} delivered, {Failed} failed, {NotConfigured} without a provider, {NoAddress} without an address.",
                    result.Created, result.UsersConsidered, result.Delivered, result.Failed, result.NotConfigured, result.NoAddress);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A failed run must not take the scheduler down; the next daily run tries again.
            logger.LogError(exception, "Billing notification run failed.");
        }
    }
}
