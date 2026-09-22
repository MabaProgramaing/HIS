using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;

namespace GreenLand.Application.Features.Integrations.Webhooks;

public sealed record WebhookCleanupResult(int Deleted);

/// <summary>
/// Prunes finished webhook deliveries once they are old enough that nobody would still be looking at one to debug a
/// receiver: <see cref="WebhookDeliveryStatus.Delivered"/> (succeeded -- kept only a short while, as proof it was sent)
/// or <see cref="WebhookDeliveryStatus.Failed"/> (gave up -- kept longer, since that is exactly the case someone comes
/// back to investigate or retry). A delivery still <see cref="WebhookDeliveryStatus.Pending"/> is never touched, however
/// old, because it may still be due for a retry.
///
/// Like every entity here, "removed" is this codebase's soft delete (<c>IsDeleted</c>): the row stops appearing to the
/// application (the list, the dispatcher, this cleaner's own next pass) but is not physically dropped from the database.
/// This keeps the queries that matter bounded; it is not disk reclamation, which is a separate, deliberately
/// unbuilt decision (this codebase never hard-deletes).
/// </summary>
public sealed class WebhookDeliveryCleaner(IApplicationDbContext dbContext, IDateTimeProvider dateTimeProvider)
{
    public static readonly TimeSpan DeliveredRetention = TimeSpan.FromDays(30);
    public static readonly TimeSpan FailedRetention = TimeSpan.FromDays(90);

    private const int BatchSize = 500;

    public async Task<WebhookCleanupResult> RunAsync(CancellationToken cancellationToken = default)
    {
        var now = dateTimeProvider.UtcNow;
        var deliveredCutoff = now - DeliveredRetention;
        var failedCutoff = now - FailedRetention;

        var deleted = 0;

        while (true)
        {
            // Ordered by Id (a time-ordered GUID): the SQLite test fixture cannot ORDER BY, or compare, a DateTimeOffset column.
            var candidates = await dbContext.WebhookDeliveries
                .Where(d => d.Status == WebhookDeliveryStatus.Delivered || d.Status == WebhookDeliveryStatus.Failed)
                .OrderBy(d => d.Id)
                .Take(BatchSize)
                .ToListAsync(cancellationToken);

            if (candidates.Count == 0)
                break;

            var due = candidates
                .Where(d => d.Status == WebhookDeliveryStatus.Delivered ? d.DeliveredAt < deliveredCutoff : d.LastAttemptAt < failedCutoff)
                .ToList();

            if (due.Count > 0)
            {
                dbContext.WebhookDeliveries.RemoveRange(due);
                await dbContext.SaveChangesAsync(cancellationToken);
                deleted += due.Count;
            }

            if (candidates.Count < BatchSize)
                break;
        }

        return new WebhookCleanupResult(deleted);
    }
}
