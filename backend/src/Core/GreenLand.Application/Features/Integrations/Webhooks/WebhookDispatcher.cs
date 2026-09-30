using System.Text.Json;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Integrations.Webhooks;

public sealed record WebhookRequest(string Url, string Body, IReadOnlyDictionary<string, string> Headers);

public sealed record WebhookSendResult(bool Succeeded, int? StatusCode, string? Error)
{
    public static WebhookSendResult Ok(int statusCode) => new(true, statusCode, null);

    public static WebhookSendResult Failed(int? statusCode, string error) => new(false, statusCode, error);
}

/// <summary>The HTTP side of a delivery, kept behind a port so the retry logic can be tested without a network.</summary>
public interface IWebhookSender
{
    Task<WebhookSendResult> SendAsync(WebhookRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Delivers queued webhooks (spec §98). Any 2xx is success; anything else -- a refusal, a timeout, an address
/// that is not allowed -- is recorded and retried with growing pauses until <see cref="WebhookDelivery.MaxAttempts"/>,
/// after which the delivery is parked for a person to look at. Delivery is at-least-once: a crash between the
/// receiver answering and the result being saved means a resend, which is why every request carries the stable
/// <c>X-Webhook-Id</c> for the receiver to de-duplicate on.
/// </summary>
public sealed class WebhookDispatcher(
    IApplicationDbContext dbContext,
    IWebhookSender sender,
    WebhookSigner signer,
    IDateTimeProvider dateTimeProvider,
    ILogger<WebhookDispatcher> logger)
{
    private const int BatchSize = 50;
    private const int ScanPageSize = 200;

    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken = default)
    {
        if (!signer.IsConfigured)
            return 0;

        var now = dateTimeProvider.UtcNow;

        // Which are due is decided here, not in SQL, and rows are ordered by Id (time-ordered GUID v7): the SQLite test
        // fixture can neither compare nor ORDER BY a DateTimeOffset column. Paged so a backlog of deliveries still
        // waiting out a pause cannot hide the ones that are due behind them.
        var due = new List<WebhookDelivery>();

        for (var skip = 0; due.Count < BatchSize; skip += ScanPageSize)
        {
            var page = await dbContext.WebhookDeliveries
                .Where(d => d.Status == WebhookDeliveryStatus.Pending)
                .OrderBy(d => d.Id)
                .Skip(skip)
                .Take(ScanPageSize)
                .ToListAsync(cancellationToken);

            due.AddRange(page.Where(d => d.IsDue(now)).Take(BatchSize - due.Count));

            if (page.Count < ScanPageSize)
                break;
        }

        if (due.Count == 0)
            return 0;

        var subscriptionIds = due.Select(d => d.WebhookSubscriptionId).Distinct().ToList();
        var subscriptions = await dbContext.WebhookSubscriptions.AsNoTracking()
            .Where(s => subscriptionIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        var attempted = 0;

        foreach (var delivery in due)
        {
            if (!subscriptions.TryGetValue(delivery.WebhookSubscriptionId, out var subscription) || !subscription.IsActive)
            {
                delivery.Abandon("The subscription is switched off.", now);
                await dbContext.SaveChangesAsync(cancellationToken);
                continue;
            }

            var timestamp = dateTimeProvider.UtcNow.ToUnixTimeSeconds();
            var secret = signer.DeriveSecret(subscription.Id, subscription.SecretVersion);

            var request = new WebhookRequest(subscription.Url, delivery.Payload, new Dictionary<string, string>
            {
                ["X-Webhook-Id"] = delivery.EventId.ToString(),
                ["X-Webhook-Event"] = delivery.EventType,
                ["X-Webhook-Timestamp"] = timestamp.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["X-Webhook-Signature"] = WebhookSigner.Sign(secret, timestamp, delivery.Payload),
            });

            WebhookSendResult result;

            try
            {
                result = await sender.SendAsync(request, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Webhook delivery {DeliveryId} could not be sent.", delivery.Id);
                result = WebhookSendResult.Failed(null, exception.GetType().Name);
            }

            var at = dateTimeProvider.UtcNow;

            if (result.Succeeded)
                delivery.RecordSuccess(result.StatusCode ?? 200, at);
            else
                delivery.RecordFailure(result.StatusCode, result.Error ?? "The receiver did not accept the delivery.", at);

            // Saved one at a time so a crash part-way loses the result of at most the delivery in flight.
            await dbContext.SaveChangesAsync(cancellationToken);
            attempted++;
        }

        return attempted;
    }

    /// <summary>The body every delivery carries. Fixed when queued so a retry sends exactly what the first attempt did.</summary>
    public static string BuildBody(Guid eventId, string eventType, DateTimeOffset occurredAt, IReadOnlyDictionary<string, string> data) =>
        JsonSerializer.Serialize(new
        {
            id = eventId,
            type = eventType,
            schemaVersion = WebhookEventTypes.SchemaVersion,
            occurredAt,
            data,
        });
}
