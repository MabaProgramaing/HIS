using System.Net;
using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Workflow;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GreenLand.Application.Features.Workflow.Engine;

/// <summary>
/// Sends queued email deliveries through the provider abstraction with bounded, provider-aware
/// retry (NTF-DEL-003): failures back off exponentially and dead-letter after the attempt budget.
/// Body content is HTML-escaped per channel (NTF-TPL-003). A provider outage never touches
/// workflow state — deliveries just wait (SWF-NFR-004).
/// </summary>
public sealed class WorkflowEmailDispatcher(
    IApplicationDbContext dbContext,
    IDateTimeProvider dateTimeProvider,
    IEmailService emailService,
    ILogger<WorkflowEmailDispatcher> logger)
{
    private const int BatchSize = 20;

    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        // Materialized by status then filtered client-side: SQLite (used by the test fixture)
        // cannot translate DateTimeOffset comparisons; the status filter keeps the scan bounded.
        var candidates = await dbContext.WorkflowNotificationDeliveries
            .Where(d => d.Status == WorkflowDeliveryStatus.Pending || d.Status == WorkflowDeliveryStatus.Failed)
            .ToListAsync(cancellationToken);
        var due = candidates.Where(d => d.IsDue(now)).Take(BatchSize).ToList();
        if (due.Count == 0)
            return 0;

        var notificationIds = due.Select(d => d.NotificationId).ToList();
        var notifications = await dbContext.WorkflowNotifications.AsNoTracking()
            .Where(n => notificationIds.Contains(n.Id))
            .ToDictionaryAsync(n => n.Id, cancellationToken);

        var sent = 0;
        foreach (var delivery in due)
        {
            var notification = notifications[delivery.NotificationId];
            try
            {
                await emailService.SendAsync(
                    delivery.RecipientAddress, notification.Title, BuildHtmlBody(notification), cancellationToken);
                delivery.MarkSent(dateTimeProvider.UtcNow);
                sent++;
            }
            catch (Exception exception)
            {
                delivery.MarkFailedAttempt(exception.Message, dateTimeProvider.UtcNow);
                logger.LogWarning(exception,
                    "Email delivery {DeliveryId} attempt {Attempt} failed ({Status}).",
                    delivery.Id, delivery.AttemptCount, delivery.Status);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return sent;
    }

    private static string BuildHtmlBody(WorkflowNotification notification)
    {
        var body = $"<p>{WebUtility.HtmlEncode(notification.Body)}</p>";
        return notification.DeepLink is null
            ? body
            : body + $"<p><a href=\"{WebUtility.HtmlEncode(notification.DeepLink)}\">Open in GreenLand HIS</a></p>";
    }
}
