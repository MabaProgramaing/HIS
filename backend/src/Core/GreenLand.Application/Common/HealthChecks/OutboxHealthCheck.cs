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
/// automatically by the dispatcher's own poll, not an outage. Always reports both counts in
/// <see cref="HealthCheckResult.Data"/> so a healthy snapshot is still visible, not just a pass/fail bit.
/// </summary>
public sealed class OutboxHealthCheck(IApplicationDbContext dbContext) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var pendingCount = await dbContext.OutboxMessages.AsNoTracking()
            .CountAsync(m => m.Status == OutboxMessageStatus.Pending, cancellationToken);

        var failedCount = await dbContext.OutboxMessages.AsNoTracking()
            .CountAsync(m => m.Status == OutboxMessageStatus.Failed, cancellationToken);

        var data = new Dictionary<string, object> { ["pending"] = pendingCount, ["failed"] = failedCount };

        return failedCount > 0
            ? HealthCheckResult.Degraded($"{failedCount} outbox message(s) failed and are awaiting retry.", data: data)
            : HealthCheckResult.Healthy("Outbox is draining normally.", data);
    }
}
