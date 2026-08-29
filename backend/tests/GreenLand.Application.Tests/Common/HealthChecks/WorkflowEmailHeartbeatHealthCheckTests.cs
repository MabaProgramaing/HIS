using GreenLand.Application.Common.HealthChecks;
using GreenLand.Application.Tests.TestDoubles;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace GreenLand.Application.Tests.Common.HealthChecks;

/// <summary>
/// P2 gap-analysis finding: of the three plain BackgroundService pollers outside Hangfire's own
/// dashboard, only the Outbox dispatcher had a health check before this. First-ever coverage for the
/// email dispatcher's heartbeat check.
/// </summary>
public sealed class WorkflowEmailHeartbeatHealthCheckTests
{
    [Fact]
    public async Task CheckHealthAsync_NeverRecorded_ReportsDegraded()
    {
        var heartbeat = new WorkflowHeartbeat(new FakeDateTimeProvider());
        var check = new WorkflowEmailHeartbeatHealthCheck(heartbeat, new FakeDateTimeProvider());

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsync_RecentSuccess_ReportsHealthy()
    {
        var clock = new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
        var heartbeat = new WorkflowHeartbeat(clock);
        heartbeat.RecordSuccess(WorkflowEmailHeartbeatHealthCheck.JobName);

        clock.UtcNow = clock.UtcNow.AddSeconds(30);
        var check = new WorkflowEmailHeartbeatHealthCheck(heartbeat, clock);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Healthy, result.Status);
    }

    [Fact]
    public async Task CheckHealthAsync_StaleSuccess_ReportsDegraded()
    {
        var clock = new MutableDateTimeProvider(new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero));
        var heartbeat = new WorkflowHeartbeat(clock);
        heartbeat.RecordSuccess(WorkflowEmailHeartbeatHealthCheck.JobName);

        clock.UtcNow = clock.UtcNow.AddMinutes(5);
        var check = new WorkflowEmailHeartbeatHealthCheck(heartbeat, clock);

        var result = await check.CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Degraded, result.Status);
        Assert.Contains("300s ago", result.Description);
    }
}
