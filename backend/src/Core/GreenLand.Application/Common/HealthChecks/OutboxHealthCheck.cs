using GreenLand.Application.Common.Interfaces;
using GreenLand.Domain.Entities.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// P2 gap-analysis finding: health checks covered only DB/Redis, with no visibility into the
/// transactional outbox backlog -- the dispatcher hosted service that drains it could die silently and
/// nothing would report it. Reports <see cref="OutboxMessageStatus.Failed"/> as
/// <see cref="HealthStatus.Degraded"/> (needs attention/retry, but the API itself is still serving
/// traffic) rather than <see cref="HealthStatus.Unhealthy"/> -- a failed outbox message is retried
/// automatically by the dispatcher's own poll, not an outage. Always reports the counts in
/// <see cref="HealthCheckResult.Data"/> so a healthy snapshot is still visible, not just a pass/fail bit.
///
/// <para>
/// <b>A dead letter is a different thing and reports as <see cref="HealthStatus.Unhealthy"/> (HIS-155).</b>
/// The Degraded reading above is justified entirely by "it will be retried"; once the attempt budget is
/// spent that sentence is false, and nothing will ever pick the row up again. For a
/// <c>Pharmacy.Dispense*</c> message that is an unbilled charge, or a credit that never reached the
/// patient's account — an exception that needs a person, which is what Unhealthy is for.
/// </para></summary>
public sealed class OutboxHealthCheck(IApplicationDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var pendingCount = await dbContext.OutboxMessages.AsNoTracking()
            .CountAsync(m => m.Status == OutboxMessageStatus.Pending, cancellationToken);

        var failedCount = await dbContext.OutboxMessages.AsNoTracking()
            .CountAsync(m => m.Status == OutboxMessageStatus.Failed, cancellationToken);

        var deadLetteredCount = await dbContext.OutboxMessages.AsNoTracking()
            .CountAsync(m => m.Status == OutboxMessageStatus.DeadLettered, cancellationToken);

        var data = new Dictionary<string, object>
        {
            ["pending"] = pendingCount,
            ["failed"] = failedCount,
            ["deadLettered"] = deadLetteredCount,
        };

        // Checked first: a single dead letter outranks any number of ordinary retries, because the
        // retries will resolve themselves and the dead letter will not.
        if (deadLetteredCount > 0)
        {
            return HealthCheckResult.Unhealthy(
                $"{deadLetteredCount} outbox message(s) exhausted their retry budget and will not be published. "
                + "A dead-lettered Pharmacy.Dispense* message is a financial exception, not a retry.",
                data: data);
        }

        return failedCount > 0
            ? HealthCheckResult.Degraded($"{failedCount} outbox message(s) failed and are awaiting retry.", data: data)
            : HealthCheckResult.Healthy("Outbox is draining normally.", data);
    }
}
