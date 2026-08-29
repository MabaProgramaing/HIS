using GreenLand.Application.Common.Interfaces;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Common.HealthChecks;

/// <summary>
/// P2 gap-analysis finding ("no visibility into background-job health"): of the three plain
/// <c>BackgroundService</c> pollers outside Hangfire's own dashboard, only the Outbox dispatcher had a
/// health check before this. Reports <see cref="HealthStatus.Degraded"/> (not <see cref="HealthStatus.Unhealthy"/>)
/// when stale -- a slow/erroring tick is retried on the next poll automatically, not an outage requiring
/// traffic to stop. A freshly started instance that has not completed its first 30-second tick yet
/// honestly reports "never run" as Degraded rather than fabricating a healthy answer it has no evidence for.
/// </summary>
public sealed class WorkflowEmailHeartbeatHealthCheck(IWorkflowHeartbeat heartbeat, IDateTimeProvider dateTimeProvider) : IHealthCheck
{
    public const string JobName = "workflow-email-dispatcher";

    /// <summary>6x the hosted service's own 30-second poll interval -- generous enough that an
    /// occasional slow tick never falsely reports Degraded, while a genuinely dead poller still gets caught.</summary>
    private static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(3);

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var lastSuccessUtc = heartbeat.GetLastSuccessUtc(JobName);

        if (lastSuccessUtc is null)
            return Task.FromResult(HealthCheckResult.Degraded("Workflow email dispatcher has not completed a successful tick yet."));

        var age = dateTimeProvider.UtcNow - lastSuccessUtc.Value;
        var data = new Dictionary<string, object> { ["lastSuccessAtUtc"] = lastSuccessUtc.Value };

        return Task.FromResult(age > StaleAfter
            ? HealthCheckResult.Degraded($"Workflow email dispatcher's last successful tick was {age.TotalSeconds:0}s ago.", data: data)
            : HealthCheckResult.Healthy("Workflow email dispatcher is ticking normally.", data));
    }
}
